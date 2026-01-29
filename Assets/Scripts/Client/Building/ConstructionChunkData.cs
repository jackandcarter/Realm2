using System;
using Building;

namespace Client.Building
{
    [Serializable]
    public class ConstructionChunkData
    {
        public ConstructionInstance.SerializableConstructionState state;
    }
}
