// Draws the act selection globe (ActGlobe.cs) as pixel art, one output pixel per cell: a flat world map (_MainTex, longitude
// across and latitude up) wrapped round a ball, the air beyond its lit edge, and the square grid behind it. The lit side shows
// the map's own colours; the shaded side moves each colour one or two steps down the stage map's ramp of greens (_Ramp, dark to
// bright), so every pixel stays one of the map's colours. Drawn with Graphics.Blit, and only when the globe has moved.
Shader "Hidden/TrashTD/ActGlobe"
{
    Properties
    {
        _MainTex ("World map", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            Name "Globe"

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            #define RAMP_COUNT 12
            #define AIR 11.0       // how far the air reaches past the globe's edge, in cells
            #define GRID 24.0      // distance between the grid lines behind the globe, in cells

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Cells;         // xy: size of the picture in cells
            float4 _Globe;         // xy: the globe's centre, in cells from the middle of the picture; z: its radius
            float4 _Turn;          // x: yaw, y: pitch, z: roll (radians)
            float4 _Ramp[RAMP_COUNT];

            // The colour on the ball, "down" steps darker
            float3 Shade(float3 ground, int down)
            {
                if (down == 0) return ground;

                // Which step of the ramp this is (square roots: the dark steps are close together in linear light)
                int index = 0;
                float nearest = 100.0;
                float3 wanted = sqrt(ground);
                for (int i = 0; i < RAMP_COUNT; i++)
                {
                    float3 gap = wanted - sqrt(_Ramp[i].rgb);
                    float difference = dot(gap, gap);
                    if (difference < nearest)
                    {
                        nearest = difference;
                        index = i;
                    }
                }
                return _Ramp[index < 2 ? 0 : max(1, index - down)].rgb;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 cell = floor(i.uv * _Cells.xy);
                float2 p = cell + 0.5 - _Cells.xy * 0.5 - _Globe.xy;
                float radius = _Globe.z;
                float r2 = dot(p, p);
                float towardsLight = (p.y - p.x) / radius; // the light comes from the top left

                if (r2 >= radius * radius)
                {
                    float rim = radius + 1.3;
                    if (r2 < rim * rim) return float4(_Ramp[towardsLight > -0.5 ? 10 : 8].rgb, 1.0);

                    float reach = (sqrt(r2) - radius) / AIR;
                    if (reach < 1.0 && towardsLight > -0.1 + reach * 0.5)
                    {
                        int band = reach < 0.25 ? 5 : reach < 0.5 ? 3 : reach < 0.75 ? 2 : 1;
                        return float4(_Ramp[band].rgb, 1.0);
                    }

                    float2 offset = fmod(abs(cell - floor(_Cells.xy * 0.5)), GRID);
                    bool onGrid = abs(offset.x - GRID * 0.5) < 0.5 || abs(offset.y - GRID * 0.5) < 0.5;
                    return float4(_Ramp[onGrid ? 1 : 0].rgb, 1.0);
                }

                float sinPitch, cosPitch, sinRoll, cosRoll;
                sincos(_Turn.y, sinPitch, cosPitch);
                sincos(_Turn.z, sinRoll, cosRoll);

                // The point of the ball under this cell, seen from the front, then turned to its place on the world
                float x = (p.x * cosRoll + p.y * sinRoll) / radius;
                float y = (p.y * cosRoll - p.x * sinRoll) / radius;
                float z = sqrt(max(0.0, 1.0 - x * x - y * y));
                float latitude = asin(clamp(y * cosPitch + z * sinPitch, -1.0, 1.0));
                float longitude = _Turn.x + atan2(x, z * cosPitch - y * sinPitch);

                // The middle of the map's pixel, so a texture filter can never blend two colours
                float2 uv = float2(frac(longitude / UNITY_TWO_PI + 0.5), latitude / UNITY_PI + 0.5);
                uv = (clamp(floor(uv * _MainTex_TexelSize.zw), 0.0, _MainTex_TexelSize.zw - 1.0) + 0.5) * _MainTex_TexelSize.xy;
                float3 ground = tex2Dlod(_MainTex, float4(uv, 0.0, 0.0)).rgb;

                float light = z * 0.62 + towardsLight * 0.52;
                return float4(Shade(ground, light > 0.42 ? 0 : light > 0.1 ? 1 : 2), 1.0);
            }
            ENDCG
        }
    }
}
