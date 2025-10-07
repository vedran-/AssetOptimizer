using System;
using System.Collections.Generic;
using System.IO;
using NightRider.AssetOptimizer.Data;
using UnityEditor;
using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class TextureUtil
    {
        const int       MinimumSameLines = 4;
        const float     Minimum9PatchSizeRatio = 0.9f;  // At least 10% reduction
        const string    RelativePathToPingo = "../Tools/pingo.exe";

        #region [Image] GetRealTextureHash()
        public static Hash128 GetRealTextureHash( Texture2D texture )
        {
            Debug.Assert( texture.imageContentsHash.isValid, $"Hash is not valid for {texture}" );
            return texture.imageContentsHash;
        }
        //public static Hash128 GetRealTextureHash( Texture2D texture )
        //{
        //    var pixels = texture.GetRawTextureData();
        //    return Hash128.Compute( Convert.ToBase64String( pixels ) );
        //}
        //System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create();
        //string GetRealTextureHash( Texture2D texture ) => GetRealTextureHash( texture.GetRawTextureData() );
        //string GetRealTextureHash( byte[] data )
        //{
        //    var hash = md5.ComputeHash( data );
        //    return BitConverter.ToString( hash ).Replace( "-", "" ).ToLowerInvariant();
        //}
        #endregion GetRealTextureHash()

        #region [Image] GetAverageHash() - gets visual hash, so two similar images will have similar hashes
        /// <summary>
        /// Implementation of AverageHash algorithm
        /// https://github.com/coenm/ImageHash/blob/develop/src/ImageHash/HashAlgorithms/AverageHash.cs
        /// </summary>
        /// <param name="sprite"></param>
        /// <param name="sprite">shapeImportance: 0 - just compare rgb; 1,2 - shape is somewhat important; 3+ - shape (silhouette) is more important than color gradients</param>
        /// <returns></returns>
        const int WIDTH = 8, HEIGHT = 8;
        const int NR_PIXELS = WIDTH * HEIGHT;
        const ulong MOST_SIGNIFICANT_BIT_MASK = 1UL << (NR_PIXELS - 1);
        //static int counter = 0;
        public static ulong GetAverageHash( Sprite sprite, uint shapeImportance = 3 )
        {
            // Convert texture to 8x8
            var result = ResizeSprite( sprite, WIDTH, HEIGHT );

#if false
        // Write resized image to PNG file
        const string outDir = "texOut";
        if( !Directory.Exists( outDir ) ) Directory.CreateDirectory( outDir );
        File.WriteAllBytes( $"{outDir}/{sprite.name}_{counter++}.png", result.EncodeToPNG() );
#endif

#if false
        var pixels = result.GetPixels();
        float averageVal = 0;
        foreach( var pix in pixels ) averageVal += pix.grayscale;
        averageVal /= pixels.Length;
#else
            var pixels = result.GetPixels32();
            ulong averageVal = 0;
            foreach( var pix in pixels )
            {
                uint sum = pix.r + (uint)pix.g + pix.b + shapeImportance * (uint)pix.a;
                averageVal += sum;
            }
            averageVal = (ulong)Math.Round( averageVal / (double)pixels.Length );
            //averageVal = averageVal / (ulong)pixels.Length;
#endif

            // Compute the hash: each bit is a pixel
            // 1 = higher than average, 0 = lower than average
            var hash = 0UL;
            var mask = MOST_SIGNIFICANT_BIT_MASK;
            foreach( var pix in pixels ) {
                uint sum = pix.r + (uint)pix.g + pix.b + shapeImportance * (uint)pix.a;
                if( sum >= averageVal ) hash |= mask;
                //if( pix.grayscale >= averageVal ) hash |= mask;
                mask >>= 1;
            }

            return hash;
        }
        #endregion GetAverageHash()

        #region [Image] ConvertPngToTexture()
        public static Texture2D ConvertPngDataToTexture( byte[] pngFileData )
        {
            // Load PNG from byte[] in memory
            // NOTE: Very important: disable mipmaps when loading, otherwise comparison between images (hash) might not work as expected
            var tex = new Texture2D(2, 2, TextureFormat.ARGB32, false, true );
            Debug.Assert( tex.mipmapCount <= 1, "Alert! Texture has mipmap data!" );
            if( !tex.LoadImage( pngFileData ) ) {
                Debug.LogError( $"Could not load image from memory!" );
                return null;
            }

#if false
        // Make all completely transparent pixels black
        // This is to avoid detecting difference in images when there is none visible
        var pixels = tex.GetPixels();
        for( int i = 0; i < pixels.Length; i++ ) if( pixels[i].a == 0 ) pixels[i] = Color.clear;
        tex.Apply();
#endif

            return tex;
        }
        #endregion ConvertPNGToTexture()
        #region [Image] ConvertTextureToPngData()
        public static byte[] ConvertTextureToPngData( Texture2D tex )
        {
            // Convert raw texture to PNG
            return tex.EncodeToPNG();
        }
        #endregion ConvertTextureToPngData()

        #region [Image] ConvertTo9Patch()
        //static bool ArePixelsSame( Color px1, Color px2 ) => px1 == px2;
        static bool ArePixelsSame( Color px1, Color px2 )
        {
            if( px1.r == px2.r && px1.g == px2.g && px1.b == px2.b )    // Check if pixels have same color (without alpha!)
            {
                // Compare alphas
                var alphaDist = Mathf.Abs( px1.a - px2.a );
                if( alphaDist < 0.15f ) return true;                     // Check if pixels alpha is less than 15% different
            }
            return false;
        }

        public static Sprite9Patched ConvertTo9Patch( Texture2D tex, string name, bool ignoreTransparentLines = true )
        {
            if( tex.width < MinimumSameLines || tex.height < MinimumSameLines ) return null;

            var pixels = tex.GetPixels();
            Debug.Assert( pixels.Length == tex.width * tex.height, $"Invalid number of pixels! Expecting {tex.width*tex.height}, but got {pixels.Length}." );

            #region - Compare every row of pixels with previous line
            int rowWidth = tex.width;
            int off1 = 0, off2 = rowWidth;
            int sameLinesInARow = 0;
            int maxSameLinesInARow = 0;
            var rowsToCut = new IntRange(0,0);
            for( int y = 1; y < tex.height; y++, off2 += rowWidth )
            {
                // Compare current with previous line, and see if they match
                bool isSameAsPreviousLine = true;
                bool isWholeLineTransparent = true;
                for( int x = 0; x < rowWidth; x++ ) {
                    var px1 = pixels[off1 + x];
                    var px2 = pixels[off2 + x];
                    if( px1.a != 0 ) isWholeLineTransparent = false;    // Found non-transparent pixel
                    else if( /*px1.a == 0 &&*/ px2.a == 0 ) continue;   // Both pixels transparent, ignore color

                    if( ArePixelsSame( px1, px2 ) ) continue;

                    //Debug.Log( $"Found not same pixel at {x},{y}: {px1} - {px2}" );
                    isSameAsPreviousLine = false;
                    break;
                }

                if( isSameAsPreviousLine && (ignoreTransparentLines ? !isWholeLineTransparent : true) ) {
                    sameLinesInARow++;
                    // Don't change off1, so we compare with original line
                } else {
                    sameLinesInARow = 0;
                    off1 = off2;            // Next offset will point to current line
                }

                // Max same lines in a row we found so far
                if( sameLinesInARow > maxSameLinesInARow ) {
                    rowsToCut.max = y;
                    rowsToCut.min = y - sameLinesInARow;
                    maxSameLinesInARow = sameLinesInARow;
                }
            }
            #endregion - Compare every row of pixels with previous line

            #region - Similarly, compare every column with previous one
            maxSameLinesInARow = sameLinesInARow = 0;
            IntRange columnsToCut = new IntRange();
            for( int x = 1; x < tex.width; x++ )
            {
                // Compare whole column with previous column
                bool isSameAsPreviousLine = true;
                bool isWholeLineTransparent = true;
                var off = x;
                for( int y = 0; y < tex.height; y++, off += rowWidth )
                {
                    var px1 = pixels[off];
                    var px2 = pixels[off-1];
                    if( px1.a != 0 ) isWholeLineTransparent = false;    // Found non-transparent pixel
                    else if( /*px1.a == 0 &&*/ px2.a == 0 ) continue;   // Both pixels transparent, ignore color

                    if( ArePixelsSame( px1, px2 ) ) continue;

                    isSameAsPreviousLine = false;
                    break;
                }

                if( isSameAsPreviousLine && (ignoreTransparentLines ? !isWholeLineTransparent : true) ) {
                    sameLinesInARow++;
                } else {
                    sameLinesInARow = 0;
                }

                // Max same lines in a row we found so far
                if( sameLinesInARow > maxSameLinesInARow ) {
                    columnsToCut.max = x;
                    columnsToCut.min = x - sameLinesInARow;
                    maxSameLinesInARow = sameLinesInARow;
                }
            }
            #endregion - Similarly, compare every column with previous one

            #region - Check ranges for rows
            if( rowsToCut.length >= MinimumSameLines ) {
                // Leave 1px border on top and 2px on bottom
                rowsToCut.min ++;
                rowsToCut.max -= 2;
                Debug.Assert( rowsToCut.min < rowsToCut.max );  // min should be smaller, otherwise we're not optimizing anything
            } else rowsToCut = new IntRange();
            #endregion - Check ranges for rows
            #region - And now check ranges for columns
            if( columnsToCut.length >= MinimumSameLines ) {
                // Leave 1px border on left and 2px on right
                columnsToCut.min ++;
                columnsToCut.max -= 2;
                Debug.Assert( columnsToCut.min < columnsToCut.max );  // min should be smaller, otherwise we're not optimizing anything
            } else columnsToCut = new IntRange();
            #endregion - And now check ranges for columns

            // Check if no optimization found
            if( rowsToCut.length == 0 && columnsToCut.length == 0 ) return null;


            int newWidth = columnsToCut.length > 0 ? (tex.width - (columnsToCut.length + 1) ) : tex.width;
            int newHeight = rowsToCut.length > 0 ? (tex.height - (rowsToCut.length + 1) ) : tex.height;
            float percentSize = (newWidth * newHeight) / (float)(tex.width * tex.height);
            if( percentSize > Minimum9PatchSizeRatio ) return null;

            // Create new raw bitmap data, with middle part removed
            Sprite9Patched sp = new Sprite9Patched();
            sp.origWidth = tex.width;
            sp.origHeight = tex.height;
            sp.width = newWidth;
            sp.height = newHeight;
            sp.cutRangeX = columnsToCut;
            sp.cutRangeY = rowsToCut;
            var newPixels = new Color[sp.width * sp.height];

            // Function to copy a single row
            void CopyLine( int destY, int srcY )
            {
                // Copy [0, min) range
                System.Array.Copy( pixels, srcY * tex.width, newPixels, destY * sp.width, sp.cutRangeX.min );

                // Copy (max, width) range
                System.Array.Copy( 
                    pixels, srcY * tex.width + sp.cutRangeX.max + 1,
                    newPixels, destY * sp.width + sp.cutRangeX.min,
                    sp.origWidth - (sp.cutRangeX.max+1)
                );
            }

            // Copy from [0, min) range
            for( int y = 0; y < sp.cutRangeY.min; y++ ) CopyLine( y, y );
            // Copy from (max, width) range
            for( int y = sp.cutRangeY.max + 1; y < sp.origHeight; y++ ) CopyLine( y - (sp.cutRangeY.length + 1), y );


            // Create new texture
            var n = new Texture2D( sp.width, sp.height, tex.format, false, true );
            n.SetPixels( newPixels );
            n.Apply();

            sp.texture = n;
            return sp;
        }
        #endregion ConvertTo9Patch()
        #region [Debug] Test9Patch()
        //[MenuItem( "Tools/*** Test 9-patch algorithm _F10" )]
        static void Test9Patch()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Textures-PSD/BP_Background white border.9patch.png" );
            var patched = ConvertTo9Patch( sprite.texture, "", true );
            Debug.Log( $"Patched from {patched.origWidth}x{patched.origHeight} to {patched.width}x{patched.height}, cut at ({patched.cutRangeX},{patched.cutRangeY})" );
            File.WriteAllBytes( "patched.png", patched.texture.EncodeToPNG() );
        }
        #endregion Test9Patch()
        

        #region [Image] OptimizeImagesForSize()
        public static bool OptimizeImagesForSize( List<string> filenames, bool createBackup, bool useLosslessCompression )
        {
            foreach( var fn in filenames ) if( !OptimizeImageForSize( fn, createBackup, useLosslessCompression ) ) return false;
            return true;    // All images optimized
        }
        #endregion OptimizeImagesForSize()
        #region [Image] OptimizeImageForSize( filename )
        public static bool OptimizeImageForSize( string filename, bool createBackup, bool useLosslessCompression )
        {
            var pingoPath = Application.dataPath + "/" + RelativePathToPingo;

            // Check if we can find Pingo
            if( !File.Exists( pingoPath ) )
            {
                EditorUtility.DisplayDialog( "Could not optimize images!", "Could not find Pingo!\nPlease visit https://css-ig.net/pingo and put the binary in <Project Folder>/Tools folder.", "OK" );
                return false;
            }

            if( createBackup )
            {
                var backupFn = filename.Substring( 0, filename.Length - 4 ) + ".backup" + Path.GetExtension( filename );
                File.Copy( filename, backupFn );
            }

            // Call Pingo to optimize image
            var psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = pingoPath;
            psi.WorkingDirectory = Path.GetDirectoryName( filename );
            psi.Arguments = $"{(useLosslessCompression ? "-s9 " : "")}\"{filename}\"";
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            //psi.RedirectStandardOutput = true;

            try
            {
                // Start the process - wait for Pingo to finish
                using( var p = System.Diagnostics.Process.Start( psi ) )
                {
                    p.WaitForExit();
                    //while( !p.HasExited )
                }
            } catch( System.Exception ex ) {
                Debug.LogError( "Error optimizing with Pingo: " + ex );
            }

            return true;
        }
        #endregion OptimizeImageForSize()
        #region [Image] OptimizeImageForSize( byte[] pngData )
        public static byte[] OptimizeImageForSize( byte[] originalPngImageData, bool useLosslessCompression )
        {
            // First save to temp file
            var fn = Path.GetTempFileName() + ".png";   // Has to have .png extension - otherwise Pingo won't recognize it
            File.WriteAllBytes( fn, originalPngImageData );

            // Optimize file
            if( !OptimizeImageForSize( fn, false, useLosslessCompression ) )
            {
                File.Delete( fn );
                return originalPngImageData;
            }

            // Read new PNG
            var ret = File.ReadAllBytes( fn );

            //// DEBUG
            //Debug.Log( $"{originalPngImageData.Length} => {ret.Length}" );
            //Debug.Log( $"{GetRealTextureHash( ConvertPngDataToTexture( originalPngImageData ) )} -> {GetRealTextureHash( ConvertPngDataToTexture( File.ReadAllBytes( fn ) ) )}" );

            // Delete temporary file, we don't need it any more
            File.Delete( fn );

            return ret;
        }
        #endregion OptimizeImageForSize()

        #region [Image] AddImageToUnityAssets()
        internal static Sprite AddImageToUnityAssets( string relativePathFilename, Vector4 spriteBorders, bool is9patched )
        {
            // And import it to Asset Database
            //AssetDatabase.Refresh(); // NOTE: not needed here, it slows down a lot
            //AssetDatabase.ImportAsset( relativePathFilename, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport );
            AssetDatabase.ImportAsset( relativePathFilename, ImportAssetOptions.ForceUpdate );

            // Change TextureImporter settings (how image is handled by Unity)
            TextureImporter ti = AssetImporter.GetAtPath(relativePathFilename) as TextureImporter;
            Debug.Assert( ti.textureType == TextureImporterType.Sprite );
            Debug.Assert( ti.spriteImportMode == SpriteImportMode.Single );
            //if( !ti.isReadable ) continue;
            ti.mipmapEnabled = false;   // Disable mipmap

            // Set Sprite borders. Particularly important for 9-patched images;
            ti.spriteBorder = spriteBorders;

            // Read TextureImporterSettings
            var tis = new TextureImporterSettings();
            ti.ReadTextureSettings( tis );

            // Set Sprite Mesh Type to FullRect for 9-patched images
            if( is9patched && tis.spriteMeshType != SpriteMeshType.FullRect ) {
                tis.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings( tis );
            }
            //if( is9patched ) Debug.Log( $"9-patched the image: {relativeFn} {ti.spriteBorder}" );

            // Save TextureImporter settings for this texture
            EditorUtility.SetDirty( ti );
            ti.SaveAndReimport();


            // Load Sprite, it should be ready by now
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>( relativePathFilename );
            return sprite;
        }
        #endregion AddImageToUnityAssets()

        #region [Image] ResizeSprite()
        public static Texture2D ResizeSprite( Sprite sprite, int width, int height )
        {
            var rt = new RenderTexture( width, height, 4 );
            var offset = sprite.textureRect.position;
            offset.x /= sprite.texture.width;
            offset.y /= sprite.texture.height;
            Vector2 scale;
            scale.x = sprite.textureRect.width / sprite.texture.width;
            scale.y = sprite.textureRect.height / sprite.texture.height;

            RenderTexture.active = rt;
            Graphics.Blit( sprite.texture, rt, scale, offset );

            var result = new Texture2D( width, height );
            result.ReadPixels( new Rect( 0, 0, width, height ), 0, 0 );
            result.Apply();
            RenderTexture.active = null;

#if false
        // Write resized image to PNG file
        const string outDir = "texOut";
        if( !Directory.Exists( outDir ) ) Directory.CreateDirectory( outDir );
        File.WriteAllBytes( $"{outDir}/{sprite.name}_{counter++}.png", result.EncodeToPNG() );
#endif

            return result;
        }
        #endregion ResizeSprite()
        #region [Image] ResizeTexture()
        public static Texture2D ResizeTexture( Texture2D texture2D, int width, int height )
        {
            var rt = new RenderTexture( width, height, 32 );

            RenderTexture.active = rt;
            Graphics.Blit( texture2D, rt );

            var result = new Texture2D( width, height );
            result.ReadPixels( new Rect( 0, 0, width, height ), 0, 0 );
            result.Apply();

#if false
        // Write resized image to PNG file
        const string outDir = "texOut";
        if( !Directory.Exists( outDir ) ) Directory.CreateDirectory( outDir );
        File.WriteAllBytes( $"{outDir}/{texture2D.name}_{counter}.png", result.EncodeToPNG() );
#endif

            return result;
        }
        #endregion ResizeTexture()
    }
}