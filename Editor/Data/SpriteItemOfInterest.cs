using System;
using System.Collections.Generic;

namespace NightRider.AssetOptimizer.Data
{
    [Serializable]
    public class SpriteItemOfInterest
    {
        public SpriteItem       item;
        public List<SpriteItem> list;

        public SpriteItemOfInterest( SpriteItem item, List<SpriteItem> list )
        {
            this.item = item;
            this.list = list;
        }
    }
}