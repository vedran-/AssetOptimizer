using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetUsageDetectorNamespace;
using NightRider.AssetOptimizer.Data;
using NightRider.AssetOptimizer.Services;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NightRider.AssetOptimizer.Util
{
    public static class AssetUtil
    {
        private static string _cachedProjectAssetsPath = null;

        public static T GetAsset<T>( string guid, string assetName, string assetPath, Object origObj = null, bool usePartOfPath = true ) where T : class
        {
            T GetAssetAtPath( string assPath ) // Returns asset on exact path and with exact name and type
            {
                if( string.IsNullOrEmpty( assPath ) ) return null;
                // Load asset(s) from path
                var assetsAtPath = AssetDatabase.LoadAllAssetsAtPath( assPath );
                // Find asset with exact name
                if( assetsAtPath is { Length: > 0 } ) {
                    foreach( var asset in assetsAtPath ) {
                        if( asset.name != assetName ) continue;
                        if( asset.GetType() == typeof(T) ) return asset as T;
                        if( ReflectionUtil.IsSubclassOfRawGeneric( typeof(T), asset.GetType() ) ) return asset as T;
                    }
                }
                return null;
            }

            string path = null;
            if( !string.IsNullOrEmpty(guid) ) path = AssetDatabase.GUIDToAssetPath( guid );         // Use path from GUID
            if( string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(assetPath) ) path = assetPath;  // No asset with that GUID, so use path directly

            var ass = GetAssetAtPath( path );
            if( ass != null ) return ass;       // Found exact asset

            // No assets with that GUID/path!
            // So look for asset by name directly.
            if( string.IsNullOrEmpty( assetName ) ) return null;
            var objs = new List<(T obj, string path)>();
            var searchStr = $"\"{assetName}\" t:{typeof(T).Name}";
            var allAssetsWithName = AssetDatabase.FindAssets( searchStr )
                .Select( AssetDatabase.GUIDToAssetPath )
                .ToList();

            // Get last part of the path
            var pathFilter = path?.Split( Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar ).LastOrDefault();
            foreach( var assPath in allAssetsWithName )
            {
                var asset = GetAssetAtPath( assPath );
                if( asset == null ) continue;
                if( objs.Any( o => o.obj == asset ) ) continue; // This exact object is already on the list

                // If Path is set, then check if it contains part of original path
                if( usePartOfPath && !string.IsNullOrEmpty(pathFilter) && !assPath.Contains(pathFilter) ) continue;

                objs.Add( (asset, assPath) );
            }

            if( objs.Count == 0 ) return null;
            if( objs.Count == 1 ) return objs[0].obj;

            // When dealing with multiple assets - better to return null, since we don't know which one is correct
            Debug.LogWarning( $"<b><color=red>Multiple assets ({objs.Count}) with name {assetName}</color></b>\n - {string.Join("\n - ", objs.Select( o => o.path ) )}\n"
                + $"Search params were: g:{guid}; n:{assetName}; p:{assetPath}", origObj );
            return null;
        }
        
        public static string GetProjectRelativePath( string origPath )
        {
            var path = Path.GetFullPath(origPath).Replace('\\', '/');
            if( _cachedProjectAssetsPath == null ) _cachedProjectAssetsPath = Application.dataPath.Replace('\\', '/');

            if( path.StartsWith( _cachedProjectAssetsPath ) ) return "Assets" + path.Substring( _cachedProjectAssetsPath.Length );
            return path;
        }
        
        public static void PingObjectInInspector( Object obj )
        {
            if( obj.SafeIsUnityNull() ) return;
            if( obj is Component ) obj = (obj as Component).gameObject;

            var assetPath = AssetDatabase.GetAssetPath( obj );
            var mainObj = AssetDatabase.LoadMainAssetAtPath( assetPath );
            if( mainObj is GameObject ) AssetDatabase.OpenAsset( mainObj ); // Unity 2020.x+ - PrefabStageUtility.OpenPrefab()
            //if( mainObj is GameObject ) 
            else
            {
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                if( stage != null && stage.prefabContentsRoot != null )
                {
                    //----PrefabUtility.RevertPrefabInstance( stage.prefabContentsRoot, InteractionMode.AutomatedAction );
                    //PrefabUtility.UnpackPrefabInstance( stage.prefabContentsRoot, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction );
                    //----PrefabUtility.SavePrefabAsset( stage.prefabContentsRoot );
                    //stage.ClearDirtiness();
                
                    //PrefabUtility.SaveAsPrefabAsset( stage.prefabContentsRoot, stage.prefabAssetPath );
                    PrefabUtility.UnloadPrefabContents( stage.prefabContentsRoot );
                
                    if( EditorSceneManager.IsPreviewScene( stage.scene ) ) EditorSceneManager.ClosePreviewScene( stage.scene );

                    //Object.DestroyImmediate( stage.prefabContentsRoot );
                    //SceneView.FrameLastActiveSceneView();
                }
            }

            // Use AssetUsageDetector to find which objects to ping
            Utilities.GetObjectsToSelectAndPing( obj, out var selection, out var pingTarget );

            if( pingTarget == null )
            {
                pingTarget = mainObj;
            }

            //Selection.activeObject = res.referencedBy;
            if( pingTarget != null ) EditorGUIUtility.PingObject( pingTarget );
            Selection.objects = new Object[] { selection };

            SceneView.FrameLastActiveSceneView();
        }
        
        public static void MoveAssetTo( SpriteItem item, MoveToTarget target, string customFolder = null )
        {
            string newPath;
            switch( target ) {
                case MoveToTarget.ToUnusedFolder:   // Replace 'Assets/xxx' with 'Assets/UNUSED/xxx' 
                    newPath = SpriteDuplicateFinder.UNUSED_FOLDER + item.path.Substring( 7 );
                    break;
                case MoveToTarget.FromUnusedFolder: newPath = item.path.Replace( SpriteDuplicateFinder.UNUSED_FOLDER, "Assets/" ); break; // Replace 'Assets/UNUSED/xxx' with 'Assets/xxx'
                
                case MoveToTarget.ToTexturePacker:      // Replace 'Assets/xxx/yyy/zzz/www.png' with 'Assets/.TexturePackerAssets/zzz/www.png'
                    var p = item.path.Split( new char[] { '/', '\\' } );
                    // Prefix folder - if it contains 'texture', then for prefix use one folder up
                    var prefix = p[p.Length-2].IndexOf("texture", StringComparison.OrdinalIgnoreCase) >= 0 ? p[p.Length-3] : p[p.Length-2];
                    newPath = SpriteDuplicateFinder.TEXTUREPACKER_FOLDER + prefix + "/" + p[p.Length-1];
                    item.isOutsideProject = true;
                    break;
                case MoveToTarget.FromTexturePacker:      // Replace 'Assets/xxx/yyy/zzz/www.png' with 'Assets/.TexturePackerAssets/zzz/www.png'
                    newPath = item.originalPath;
                    item.isOutsideProject = false;
                    break;

                case MoveToTarget.ToTrash:          // Move item to trash
                    Debug.Log( $"Moving {item.path} to TRASH" );
                    AssetDatabase.MoveAssetToTrash( item.path );
                    item.path = SpriteDuplicateFinder.TRASH_FOLDER;
                    item.isOutsideProject = true;
                    //item.objectsInAssetFile = 0;
                    return;

                case MoveToTarget.CustomFolder:     // Custom folder
                    newPath = customFolder;
                    break;

                default: throw new ArgumentException( target.ToString() );
            }

            #region Create a new directory, if needed
            try
            {
                if( !Directory.Exists( Path.GetDirectoryName( newPath ) ) )
                {
                    Directory.CreateDirectory( Path.GetDirectoryName( newPath ) );
                    AssetDatabase.Refresh();
                }
            } catch( Exception ) {
                Debug.LogError( $"Error creating directory {newPath}" );
                return;
            }
            #endregion Create a new directory, if needed

            Debug.Log( $"Moving {item.path} ==> {newPath}" );

            try
            {
                if( string.IsNullOrEmpty( AssetDatabase.ValidateMoveAsset( item.path, newPath ) ) )
                {
                    // Try moving the asset using Unity
                    AssetDatabase.MoveAsset( item.path, newPath );
                } else {
                    // Unity move would fail, move files directly (.png and .meta)

                    if( File.Exists( newPath ) || File.Exists( newPath + ".meta" ) )
                    {
                        var err = $"Destination files '{newPath}' or '{newPath}.meta' already exist! Aborting move.";
                        Debug.LogError( err );
                        EditorUtility.DisplayDialog( "Error moving asset", err, "OK" );
                        return;
                    }

                    File.Move( item.path, newPath );
                    File.Move( item.path + ".meta", newPath + ".meta" );
                    AssetDatabase.Refresh();
                }

                item.path = newPath;

            } catch( Exception ex ) {
                item.path = "<b><color=red>ERROR:</color></b> " + ex.Message;
            }
        }
    }
}