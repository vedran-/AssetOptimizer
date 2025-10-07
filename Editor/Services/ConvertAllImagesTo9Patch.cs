using System;
using System.IO;
using NightRider.AssetOptimizer.Util;
using UnityEditor;
using UnityEngine;

namespace NightRider.AssetOptimizer.Services
{
    public static class ConvertAllImagesTo9Patch
    {
        [MenuItem("Tools/Asset Optimizer/Optimize ALL Asset Images to 9-Patch", priority = 2000)]
        public static void OptimizeAllAssetImages()
        {
            if( !EditorUtility.DisplayDialog( "Convert all images to 9-patch?", "This will convert all .png images in the Assets folder to 9-patch and save them to TempImgs folder next to the project folder. Continue?", "Yes", "No" ) )
            {
                return;
            }
            
            if (!Directory.Exists($"{Application.dataPath}/../TempImgs"))
            {
                Directory.CreateDirectory( $"{Application.dataPath}/../TempImgs" );
            }
            
            // 9-patch all images in Asset folder
            var pngs = Directory.GetFiles( Application.dataPath, "*.png", SearchOption.AllDirectories );

            try
            {
                foreach( var png in pngs )
                {
                    var png2 = png;
                    var bytes = File.ReadAllBytes( png2 );
                    var patched = TextureUtil.ConvertTo9Patch( TextureUtil.ConvertPngDataToTexture(bytes), png );
                    if( patched != null )
                    {
                        Debug.Assert( patched.texture != null );
                        int percImg = (100 * patched.width * patched.height) / (patched.origWidth * patched.origHeight);
                        //int percFile = (100 * bytes.Length) / (patched.pngData.Length);
                        var fn = $"{Application.dataPath}/../TempImgs/{Path.GetFileNameWithoutExtension(png2)}.9p.{percImg:000} perc.png";
                        File.WriteAllBytes( fn, TextureUtil.ConvertTextureToPngData(patched.texture) );
                        Debug.Log( $"{percImg}% from original: Converted {png} to 9-patch" );
                    }

                    if( png2 != png ) break;
                }
            } catch( Exception ex )
            {
                Debug.LogWarning( ex );
            }
        }
    }
}