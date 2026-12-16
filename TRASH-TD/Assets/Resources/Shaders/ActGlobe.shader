// Draws the act selection globe (ActGlobe.cs) as pixel art, one output pixel per cell: a flat world map (_MainTex, longitude
// across and latitude up) wrapped round a ball, the air beyond its lit edge, and space round it (_SkyTex, painted by
// ActGlobeSky.cs one pixel per cell: red is a colour behind the globe, green one in front of it, both steps of the ramp, 0 for
// nothing; so the near half of an orbit passes over the globe and the far half behind it). The lit side shows
// the map's own colours; the shaded side moves each colour one or two steps down the stage map's ramp of greens (_Ramp, dark to
// bright), so every pixel stays one of the map's colours. Drifting smog (_SmogTex, two layers moving apart) lifts the
// ground it covers one step up the ramp, solid where it is thick and every other pixel where it is thin. While the screen
// is opening the picture is drawn down to a bright scan line (_Reveal) and is dark below it. Drawn with Graphics.Blit, only
// when something in it has changed.
Shader "Hidden/TrashTD/ActGlobe"
{
    Properties
    {
        _MainTex ("World map", 2D) = "black" {}
        _SmogTex ("Smog", 2D) = "black" {}
        _SkyTex ("Sky", 2D) = "black" {}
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
            #define SKY_STEP 16.0  // a step of the ramp in the sky texture's bytes (ActGlobeSky.ValueStep)
            #define SMOG_THICK 0.64
            #define SMOG_THIN 0.57

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Cells;         // xy: size of the picture in cells
            float4 _Globe;         // xy: the globe's centre, in cells from the middle of the picture; z: its radius
            float4 _Turn;          // x: yaw, y: pitch, z: roll (radians)
            float4 _Ramp[RAMP_COUNT];
            sampler2D _SmogTex;
            float4 _Smog;          // x, y: how far the two layers of smog have drifted (texture widths); z: 1 for smog
            float4 _Reveal;        // x: how much of the picture is drawn, from the top (1: all of it)
            sampler2D _SkyTex;

            float3 RampAt(float value)
            {
                return _Ramp[min(RAMP_COUNT - 1, (int)round(value * 255.0 / SKY_STEP))].rgb;
            }

            // The colour on the ball, "up" steps brighter for smog, then "down" steps darker for the shaded side
            float3 Shade(float3 ground, int up, int down)
            {
                if (up == 0 && down == 0) return ground;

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
                index = min(RAMP_COUNT - 1, index + up);
                if (down == 0) return _Ramp[index].rgb;
                return _Ramp[index < 2 ? 0 : max(1, index - down)].rgb;
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 cell = floor(i.uv * _Cells.xy);

                // Opening: dark below the scan line, the line itself bright, and a step of glow just above it
                if (_Reveal.x < 1.0)
                {
                    float scan = _Reveal.x * _Cells.y - (_Cells.y - cell.y - 0.5);
                    if (scan < 0.0) return float4(_Ramp[0].rgb, 1.0);
                    if (scan < 1.0) return float4(_Ramp[11].rgb, 1.0);
                }

                // In front of the globe: the near half of an orbit
                float4 sky = tex2Dlod(_SkyTex, float4((cell + 0.5) / _Cells.xy, 0.0, 0.0));
                if (sky.g > 0.5 * SKY_STEP / 255.0) return float4(RampAt(sky.g), 1.0);

                float2 p = cell + 0.5 - _Cells.xy * 0.5 - _Globe.xy;
                float radius = _Globe.z;
                float r2 = dot(p, p);
                float towardsLight = (p.y - p.x) / radius; // the light comes from the top left

                if (r2 >= radius * radius)
                {
                    float rim = radius + 1.3;
                    if (r2 < rim * rim) return float4(_Ramp[towardsLight > -0.5 ? 10 : 8].rgb, 1.0);
                    // Behind it: stars, wrecks, the bearing ring and the far half of an orbit, over the air
                    if (sky.r > 0.5 * SKY_STEP / 255.0) return float4(RampAt(sky.r), 1.0);

                    float reach = (sqrt(r2) - radius) / AIR;
                    if (reach < 1.0 && towardsLight > -0.1 + reach * 0.5)
                    {
                        int band = reach < 0.25 ? 5 : reach < 0.5 ? 3 : reach < 0.75 ? 2 : 1;
                        return float4(_Ramp[band].rgb, 1.0);
                    }
                    return float4(_Ramp[0].rgb, 1.0);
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

                int up = 0;
                if (_Smog.z > 0.5)
                {
                    float2 smogUv = float2(uv.x, latitude / UNITY_PI + 0.5);
                    float smog = 0.5 * (tex2Dlod(_SmogTex, float4(frac(smogUv.x + _Smog.x), smogUv.y, 0.0, 0.0)).r
                        + tex2Dlod(_SmogTex, float4(frac(0.37 - smogUv.x + _Smog.y), 1.0 - smogUv.y, 0.0, 0.0)).r);
                    bool checker = fmod(cell.x + cell.y, 2.0) < 0.5;
                    up = smog > SMOG_THICK || (smog > SMOG_THIN && checker) ? 1 : 0;
                }

                float light = z * 0.62 + towardsLight * 0.52;
                float3 colour = Shade(ground, up, light > 0.42 ? 0 : light > 0.1 ? 1 : 2);
                if (_Reveal.x < 1.0 && _Reveal.x * _Cells.y - (_Cells.y - cell.y - 0.5) < 3.0) colour = Shade(colour, 1, 0);
                return float4(colour, 1.0);
            }
            ENDCG
        }
    }
}
