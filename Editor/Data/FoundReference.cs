using System;
using Object = UnityEngine.Object;

namespace NightRider.AssetOptimizer.Data
{
    [Serializable]
    public struct FoundReference
    {
        public Object   searchedObject;
        public Object   referencedBy;
    }
}