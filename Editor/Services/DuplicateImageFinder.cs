using System.Collections.Generic;
using System.IO;
using NightRider.AssetOptimizer.Util;
using UnityEditor;
using UnityEngine;

namespace NightRider.AssetOptimizer.Services
{
    public class DuplicateImageFinder
    {
        private readonly string assetSearchPath = "";
        private readonly Dictionary<Hash128, List<string>> assetHashToPath = new Dictionary<Hash128, List<string>>();

        public DuplicateImageFinder( string assetSearchPath )
        {
            this.assetSearchPath = assetSearchPath;

            CreateListOfAssetHashs();
        }

        private void CreateListOfAssetHashs()
        {
            List<string> duplicateAssets = new List<string>();
            //var imageFiles = Directory.GetFiles( root, "*.*", SearchOption.AllDirectories ).Where( s => s.EndsWith(".png") || s.EndsWith(".jpg") );
            var imageFiles = Directory.GetFiles( assetSearchPath, "*.png", SearchOption.AllDirectories );
            foreach( var imageFilePath in imageFiles )
            {
                var filePath = AssetUtil.GetProjectRelativePath( imageFilePath );

                // Calculate MD5 hash for pixels itself
                var tex = TextureUtil.ConvertPngDataToTexture( File.ReadAllBytes(imageFilePath) );
                var hash = TextureUtil.GetRealTextureHash( tex );
                if( assetHashToPath.ContainsKey(hash) ) {
                    duplicateAssets.Add( $"{filePath} and {assetHashToPath[hash][0]}" );
                    //Debug.LogWarning( $"Duplicate assets: {assetHashToPath[hash]} and {pngFilePath}" );
                }

                //DEBUG - File.WriteAllBytes( Application.dataPath + "/Textures-Duplo/1_" + hash, tex.GetRawTextureData() );

                // Unique file (for now), add it to list of hashes
                if( !assetHashToPath.ContainsKey( hash ) ) assetHashToPath[hash] = new List<string>();
                assetHashToPath[hash].Add( filePath );
            }

            if( duplicateAssets.Count > 0 ) {
                Debug.LogWarning( $"Found {duplicateAssets.Count} duplicate assets already in the project:  \n{string.Join("\n  ", duplicateAssets)}" );
            }

        }

        /// <summary>
        /// Returns path to duplicate texture which already exists in search path, or null if no duplicate images found.
        /// </summary>
        /// <param name="texture"></param>
        /// <param name="spriteBorders"></param>
        /// <returns></returns>
        public Sprite FindDuplicateImage( Texture2D texture, Vector4 spriteBorders )
        {
            if( assetHashToPath.Count == 0 ) return null;   // Don't have any hashes to compare to

            // Calculate hash for our image
            var ourHash = TextureUtil.GetRealTextureHash( texture );

            // Hash not on list - new file (for now)
            if( !assetHashToPath.ContainsKey( ourHash ) ) return null;

            // We found one or more exact images in our hash!
            foreach( var duplicateFilename in assetHashToPath[ourHash] )
            {
                // Check if duplicate image also uses same sprite borders (9-patch data) as we do.
                // If it doesn't, then we'll have to create a new image
                TextureImporter ti = AssetImporter.GetAtPath(duplicateFilename) as TextureImporter;
                if( ti == null ) {
                    Debug.LogError( $"Image not imported to Asset database, so we can't check for sprite border! {duplicateFilename}" );
                    continue;
                }
                if( ti.spriteBorder != spriteBorders ) {
                    Debug.LogWarning( $"Found duplicate image but with different spriteBorder! {duplicateFilename}." );
                    continue;
                }

                // Found this exact asset - it already exists!
                return AssetDatabase.LoadAssetAtPath<Sprite>( duplicateFilename );
            }

            // No exact asset found
            return null;
        }
 
        public void OnAddedNewImage( Texture2D texture, string filename )
        {
            var hash = TextureUtil.GetRealTextureHash( texture );

            if( assetHashToPath.ContainsKey( hash ) ) {
                Debug.Log( $"Hash for {filename} already present - duplicate with {assetHashToPath[hash]}. We will use our filename from now on." );
            }

            // It is very important that paths are project-relative, otherwise AssetDatabase refuses to work with them
            if( !assetHashToPath.ContainsKey( hash ) ) assetHashToPath[hash] = new List<string>();
            assetHashToPath[hash].Add( AssetUtil.GetProjectRelativePath( filename ) );
        }
    }
}