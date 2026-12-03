using UnityEngine;

namespace TrashTD.Core.GameLoop
{
    // The stage's Light 2D lights (StageData.lighting), created when the stage starts.
    public partial class StageBootstrapper
    {
        private GameObject stageLights;

        /// <summary>The root of the lights this stage created (null when the stage has lighting switched off).</summary>
        public GameObject StageLights => stageLights;

        private void SpawnStageLights()
        {
            if (stageLights != null) Destroy(stageLights);
            stageLights = StageLightBuilder.Build(
                stageData, transform, StageArtLayout.GetGridBottomLeft(gridManager), gridManager.CellSize);
        }
    }
}
