using System;
using NightRider.AssetOptimizer.Util;
using UnityEngine;

namespace NightRider.AssetOptimizer.Data
{
    [Serializable]
    public class SpriteItem
    {
        public string   name;
        public string   path;
        public Vector2  size;
        public int      objectsInAssetFile;

        internal Sprite     sprite;
        internal ulong      averageHash;
        internal Hash128    realHash;
        internal int        searchResultsCount = -1;

        internal string     originalPath;
        internal bool       isOutsideProject = false;

        #region SpriteItem()
        public SpriteItem( Sprite sprite, string path, int objectsInAssetFile )
        {
            this.path = path;
            this.originalPath = path;
            this.objectsInAssetFile = objectsInAssetFile;

            if( sprite == null ) {
                Debug.LogError( $"Critical error: no sprite set for path '{path}'!" );
                return;
            }

            name = sprite.name;
            size = sprite.textureRect.size;

            averageHash = TextureUtil.GetAverageHash( sprite, 3 );

            // As sprite (could be) part of atlas, make copy of Sprite as a new Texture
            var spriteCopy = TextureUtil.ResizeSprite( sprite, Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y) );
            realHash = TextureUtil.GetRealTextureHash( spriteCopy );
        }
        #endregion SpriteItem()

        internal void LoadSprite()
        {
            sprite = AssetUtil.GetAsset<Sprite>( null, name, path );
        }

        internal bool SimilarTo( SpriteItem sprite2, int maxBitsDifference, out int differentBits )
        {
            differentBits = MathUtil.CountDifferentBits( averageHash, sprite2.averageHash );
            return differentBits < maxBitsDifference;   // Less than X bits difference
        }
    }
}