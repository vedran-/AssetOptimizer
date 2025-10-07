using System.Collections.Generic;
using System.IO;
using AssetUsageDetectorNamespace;
using NightRider.AssetOptimizer.Data;
using UnityEditor;
using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class SearchUtil
    {
        #region SearchForDuplicatesInFolders()
        [MenuItem( "Assets/Search for duplicates in folders" )]
        private static void SearchForDuplicatesInFolders()
        {
            var window = Services.SpriteDuplicateFinder.OpenWindowWithReturnValue();

            window.foldersToSearch.Clear();
            foreach( var obj in Selection.objects )
            {
                // Return true, if selected object(s) are folders
                var path = AssetDatabase.GetAssetPath( obj );
                if( !path.EndsWith( "/" ) ) path += "/";    // Make sure path ends in '/'
                if( !Directory.Exists( path ) ) continue;   // Not a folder

                window.foldersToSearch.Add( path );
            }
        }
        [MenuItem( "Assets/Search for duplicates in folders", true )]
        private static bool SearchForDuplicatesInFoldersCheck()
        {
            foreach( var obj in Selection.objects )
            {
                // Return true, if selected object(s) are folders
                var path = AssetDatabase.GetAssetPath( obj );
                //Debug.Log( path );
                if( Directory.Exists( path ) ) return true;
            }
            return false;
        }
        #endregion SearchForDuplicatesInFolders()

        /// <summary>
        /// Searches for all asset references, using amazing AssetUsageDetector plugin.
        /// </summary>
        /// <param name="objectsToSearch"></param>
        /// <param name="refactoringFunction">If set, this function can change reference to some other value!</param>
        /// <returns></returns>
        public static List<FoundReference> SearchAssetReferences( Object[] objectsToSearch, SearchRefactoring refactoringFunction = null )
        {
            //Debug.Log( $"Starting search for {string.Join( "; ", objectsToSearch.Select( o => o.name ) )}" );

            // Search for objects
            var aud = new AssetUsageDetector();
            var searchResult = aud.Run( new AssetUsageDetector.Parameters()
            {
                objectsToSearch = objectsToSearch,
                calculateUnusedObjects = true,
                lazySceneSearch = false,
                searchRefactoring = refactoringFunction
            } );

            // Create list of all references
            var refObjs = new List<FoundReference>();
            foreach( var r in searchResult )
            {
                //Debug.Log( $"Found {r.Title} with {r.NumberOfReferences} references" );
                foreach( var rr in r )
                {
                    for( int li = 0; li < rr.NumberOfOutgoingLinks; li++ )
                    {
                        var link = rr[li];
                        var o = link.targetNode.UnityObject;
                        //Debug.Log( $"Found link: {link.targetNode.Label} {link.targetNode.NumberOfOutgoingLinks}", o );

                        var n = new FoundReference() {
                            searchedObject = rr.UnityObject,
                            referencedBy = link.targetNode.UnityObject
                        };

                        refObjs.Add( n );
                    }
                }
            }

            //Debug.Log( $"Found {refObjs.Count} objects" );
            return refObjs;
        }
    }
}