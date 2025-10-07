//#define FILL_WITH_DEBUG_VALUES
//#define USE_TABLE_FOR_DRAWING

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AssetUsageDetectorNamespace;
using NightRider.AssetOptimizer.Data;
using NightRider.AssetOptimizer.Util;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NightRider.AssetOptimizer.Services
{
    /// <summary>
    /// Searching for duplicate & visually similar images
    /// </summary>
    public sealed class SpriteDuplicateFinder : EditorWindow
    {
        // NOTE: Folder names should end with slash '/'!
        public const string UNUSED_FOLDER = "Assets/UNUSED/Textures/";
        public const string TEXTUREPACKER_FOLDER = "Assets/.TexturePackerAssets/";
        public const string TRASH_FOLDER = "TRASH/";
        
        #region OpenWindow()
        [MenuItem("Tools/Asset Optimizer/Find Duplicate && Similar Images", priority = 201)]
        private static void OpenWindow() => OpenWindowWithReturnValue();
        public static SpriteDuplicateFinder OpenWindowWithReturnValue()
        {
            var w = GetWindow<SpriteDuplicateFinder>();
            w.titleContent = new GUIContent("Sprite Duplicate Finder");
            w.minSize = new Vector2( 745, 400 );
            w.Show();
            return w;
        }
        #endregion OpenWindow()

        #region [Variables] Searching for duplicate & similar images
        // Search Options
        enum ViewMode { ViewDuplicateNames, ViewVisuallySimilarImages }
        ViewMode        viewMode = ViewMode.ViewDuplicateNames;

        bool            searchOnlySingleSprites = true;     // If set, it will use only sprites which are 'alone' in asset (meaning, not in sprite atlas)
        bool            ignoreSpritesInUnusedFolder = true; // If set, it will ignore files in Assets/UNUSED folder
        int             maxVisualDifferencePercent = 5;     // 5%
        int             maxVisualDifferenceBits;            // Recalculated each frame
        bool            searchInTexturePackerFolder = false; // If set, it will also search whole TexturePacker folder
        string          requiredSpriteNamePrefix = "";      // Filter: required prefix for sprite (can be empty)
        [SerializeField, HideInInspector]
        internal List<string>    foldersToSearch = new List<string>();

        // Items we work with
        [SerializeField, HideInInspector]
        List<SpriteItem>            allSprites;
        [SerializeField, HideInInspector]
        List<SpriteItemOfInterest>  spritesWithDuplicateNames = null;
        [SerializeField, HideInInspector]
        List<SpriteItemOfInterest>  visuallySimilarSprites = null;
        int currentItemIndex = 0;

        // Search results
        [SerializeField, HideInInspector]
        List<FoundReference>    usageSearchResults;
        SpriteItem              searchedItemUsage = null;

        // GUI variables
        static GUIStyle styleLabel, styleTitle, styleImageText, styleUnusedText, styleButton;
        Vector2 scrollPosition;
        Vector2 searchScrollPos;
        float windowWidth;

        private static readonly Color searchInFoldersColor = new Color( 0.15f, 0.15f, 0 );// Color.Lerp( Color.black, Color.cyan, 0.4f );
        private static readonly Color searchButtonColor = Color.Lerp( Color.black, Color.green, 0.6f );
        private Color origContentCol, origBgColor, origColor;

        private readonly Color colItemBg = new Color(0.25f, 0.25f, 0.25f, 0.8f);
        private static string lastUsedDirectory = ".";
        
        #endregion [Variables] Searching for duplicate & similar images

        private void OnEnable()
        {
            //Debug.Log( "<b><color=cyan>ON ENABLE</color></b>" );

            // On enable, which happens on domain reload, re-serialization of all the elements happen.
            // We want to undo that, since then all the list will have elements which will have same data, but will be different instances
            // So use allSprites as basis, to recreate all other lists from it.
            SpriteItem GetOriginalItem( SpriteItem item )
            {
                for( int i=0; allSprites != null && i < allSprites.Count; i++ )
                {
                    if( item.originalPath != allSprites[i].originalPath ) continue;
                    if( item.path != allSprites[i].path ) continue;
                    if( item.name != allSprites[i].name ) continue;
                    if( item.realHash != allSprites[i].realHash ) continue;
                    return allSprites[i];
                }

                Debug.LogError( $"No original item for {item.name} / {item.path}!" );
                return item;
            }
            if( spritesWithDuplicateNames != null ) foreach( var si in spritesWithDuplicateNames ) {
                si.item = GetOriginalItem( si.item );
                for( int i = 0; i < si.list.Count; i++ ) si.list[i] = GetOriginalItem( si.list[i] );
            }
            if( visuallySimilarSprites != null ) foreach( var si in visuallySimilarSprites ) {
                si.item = GetOriginalItem( si.item );
                for( int i = 0; i < si.list.Count; i++ ) si.list[i] = GetOriginalItem( si.list[i] );
            }

            // We'll erase search results though
            usageSearchResults = null;
            searchedItemUsage = null;

            // Try to force garbage collector
            GC.Collect();
            Resources.UnloadUnusedAssets();
        }
        private void OnDestroy()
        {
            //Debug.Log( "<b><color=cyan>ON DESTROY</color></b>" );
            UnloadMemory();
        }


        private void OnGUI()
        {
            #region DEBUG - fill test data
#if FILL_WITH_DEBUG_VALUES
        if( spritesWithDuplicateNames == null )
        {
            spritesWithDuplicateNames = new List<(SpriteItem item, List<SpriteItem> list)>();

            var sprs = new List<Sprite>();
            sprs.Add( AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Scenes/Battle Pass/TexturesToPack/BP_Arrow R.png" ) );
            sprs.Add( AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Textures/FX/fire_anim.png" ) );
            sprs.Add( AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Textures/FX/glow.png" ) );
            sprs.Add( AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Textures/FX/snowflake.png" ) );
            sprs.Add( AssetDatabase.LoadAssetAtPath<Sprite>( "Assets/Textures/FX/star_anim_full.png" ) );

            var list = new List<SpriteItem>();
            foreach( var s in sprs ) list.Add( new SpriteItem( s, AssetDatabase.GetAssetPath( s ), 12 ) );
            foreach( var i in list ) spritesWithDuplicateNames.Add( (i, list) );
            list[2].isOutsideProject = true;

            visuallySimilarSprites = spritesWithDuplicateNames;
        }
#endif
            #endregion DEBUG - fill test data

            #region Create GUI styles
            if( styleLabel == null ) {
                styleLabel = new GUIStyle( "label" ) {
                    richText = true,
                    clipping = TextClipping.Overflow,
                    wordWrap = false,
                    alignment = TextAnchor.UpperLeft
                };
                styleTitle = new GUIStyle( styleLabel ) {
                    alignment = TextAnchor.MiddleLeft,
                    fontStyle = FontStyle.Bold
                };
                styleImageText = new GUIStyle( "label" ) {
                    alignment = TextAnchor.LowerCenter,
                    fontSize = styleLabel.fontSize - 2,
                    margin = new RectOffset( 0, 0, 12, 12 )
                };
                styleUnusedText = new GUIStyle( EditorStyles.label ) {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    clipping = TextClipping.Overflow,
                    wordWrap = false
                };
                styleButton = new GUIStyle( "button" ) {
                    richText = true
                };
            }

            origContentCol = GUI.contentColor;
            origBgColor = GUI.backgroundColor;
            origColor = GUI.color;

            #endregion Create GUI styles

            // Get item we'll work with, and list connected to it
            SpriteItem selectedItem = null;
            List<SpriteItem> similarSpritesToSelected = null;
            var spritesList = viewMode == ViewMode.ViewDuplicateNames ? spritesWithDuplicateNames : visuallySimilarSprites;
            if( spritesList != null && spritesList.Count > 0 )
            {
                if( currentItemIndex < 0 ) currentItemIndex = spritesList.Count - 1;
                if( currentItemIndex >= spritesList.Count ) currentItemIndex = 0;
                selectedItem = spritesList[currentItemIndex].item;
                similarSpritesToSelected = spritesList[currentItemIndex].list;
            }

            #region Draw top menu controls - Search Options
            bool searchingInFolders = foldersToSearch.Count > 0;
            var toolbarRect = EditorGUILayout.BeginVertical();
            if( toolbarRect.width != 0 ) windowWidth = toolbarRect.width;
            GUILayout.Space( 8 );
            EditorGUILayout.BeginHorizontal();
            GUIUtil.DrawRect( toolbarRect, Color.black );    // Draw bg

            GUILayout.BeginVertical();
            GUILayout.BeginHorizontal();

            GUILayout.Space( 6 );
            GUILayout.Label( "<size=14>OPTIONS</size>", styleTitle, GUILayout.Width(74), GUILayout.Height(28) );

            // Max visual difference (percent)
            EditorGUILayout.BeginVertical( GUILayout.Width( 190 ) );
            GUILayout.BeginHorizontal();
            GUILayout.Label( new GUIContent( "Max visual diff:", "Maximum percent images can differentiate visually, to be considered similar. Recommended value is 5, for 5%" ), GUILayout.Width( 90 ) );
            maxVisualDifferencePercent = EditorGUILayout.IntField( maxVisualDifferencePercent, GUILayout.Width( 50 ) );
            GUILayout.Label( "%" );
            if( maxVisualDifferencePercent < 0 ) maxVisualDifferencePercent = 0;
            if( maxVisualDifferencePercent > 100 ) maxVisualDifferencePercent = 100;
            maxVisualDifferenceBits = Mathf.RoundToInt( maxVisualDifferencePercent * 64 / 100f );
            GUILayout.EndHorizontal();
            //Debug.Log( $"Perc: {maxVisualDifferencePercent} => bits: {maxVisualDifferenceBits}" );

            // Required Sprite name prefix
            GUILayout.BeginHorizontal();
            GUILayout.Label( new GUIContent( "Name prefix:", "If set, it will only work with Sprites which have this prefix" ), GUILayout.Width( 90 ) );
            requiredSpriteNamePrefix = EditorGUILayout.TextField( requiredSpriteNamePrefix, GUILayout.Width( 70 ) );
            GUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();


            // Search only sprites which are single in asset
            EditorGUILayout.BeginVertical( GUILayout.Width(194) );
            searchOnlySingleSprites = GUILayout.Toggle( searchOnlySingleSprites, 
                new GUIContent("Search only non-atlas sprites", "If set, it will skip all Sprites which are already in atlases"),
                GUILayout.Width(180) );

            // Ignore sprites in UNUSED folder
            GUI.enabled = !searchingInFolders;
            ignoreSpritesInUnusedFolder = GUILayout.Toggle( ignoreSpritesInUnusedFolder, 
                new GUIContent("Ignore UNUSED folder", $"If set, it will ignore sprites in {UNUSED_FOLDER} folder"), GUILayout.Width(180) );
            EditorGUILayout.EndVertical();
            GUI.enabled = true;


            GUILayout.Space( 8 );
            searchInTexturePackerFolder = GUILayout.Toggle( searchInTexturePackerFolder,
                new GUIContent( "Include TexturePacker folder (!)", "If set, it will also include TexturePacker folder in search. Warning: this takes a lot of time and A LOT of memory!" ),
                GUILayout.Width( 180 ), GUILayout.Height(30) );

            GUILayout.EndHorizontal();

            Rect rect;
            if( searchingInFolders )
            {
                rect = EditorGUILayout.BeginVertical();
                GUIUtil.DrawRect( rect, searchInFoldersColor );
                GUILayout.Label( $"<b>Search all Sprites in folders:</b>      <size=10>(note: ignores some search settings)</size>", styleLabel );
                GUILayout.Space( 12 );
                foreach( var folder in foldersToSearch ) {
                    GUILayout.Label( $" - {folder}", styleLabel );
                }
                GUI.backgroundColor = searchInFoldersColor;
                if( GUI.Button( rect.AlignRight( 140 ).AddX(-4).AlignMiddle( EditorStyles.label.lineHeight*1.4f ), "Clear folders list" ) ) {
                    foldersToSearch.Clear();
                }
                GUI.backgroundColor = origBgColor;
                EditorGUILayout.EndVertical();
                GUILayout.Space( 6 );
            }
            GUILayout.EndVertical();

        
            // SEARCH button!
            GUILayout.Space( 80 );    // Reserve space for 'Search' button
            GUI.backgroundColor = searchButtonColor;
            if( GUI.Button( toolbarRect.AlignRight(80).Expand(-6, -6), "<b>SEARCH</b>", styleButton ) ) {
                SearchProjectForSprites();
            }
            GUI.backgroundColor = origBgColor;
            EditorGUILayout.EndHorizontal();
            //GUILayout.Space( 8 );
            EditorGUILayout.EndVertical();
            #endregion Draw top menu controls

            if( spritesWithDuplicateNames == null ) 
            {
                return;
            }

            #region Draw item navigation (left-right)
            rect = EditorGUILayout.GetControlRect( false, 40 );
            GUIUtil.DrawRect( rect, Color.black );        
            GUI.Label( rect.AddXMin(46).AddXMax(-46), $"Sprite {currentItemIndex+1} of {spritesList?.Count}: <color=yellow>{selectedItem?.name}</color>", styleTitle );
            if( GUI.Button( rect.AlignLeft( 40 ), "<" ) ) currentItemIndex--;
            if( GUI.Button( rect.AlignRight( 40 ), ">" ) ) currentItemIndex++;
            #endregion Draw item navigation (left-right)

            #region Viewing options
            rect = EditorGUILayout.BeginHorizontal();
            GUIUtil.DrawRect( rect, Color.black );
            GUILayout.Label( "Viewing options", GUILayout.Width( 120 ) );

            GUIUtil.ToggleButton( "View Duplicate Names", viewMode == ViewMode.ViewDuplicateNames,
                //(isSet) => SetSearchType( isSet ? SearchType.SearchDuplicateNames : SearchType.SearchVisuallySimilarImages, spriteItem ) );
                (isSet) => SetSearchType( ViewMode.ViewDuplicateNames, selectedItem ) );

            GUIUtil.ToggleButton( "View Visually Similar Images", viewMode == ViewMode.ViewVisuallySimilarImages,
                //(isSet) => SetSearchType( !isSet ? SearchType.SearchDuplicateNames : SearchType.SearchVisuallySimilarImages, spriteItem ) );
                (isSet) => SetSearchType( ViewMode.ViewVisuallySimilarImages, selectedItem ) );

            GUILayout.Space( 120 );
            EditorGUILayout.EndHorizontal();
            #endregion Viewing options

            #region Check user keys
            var e = Event.current;
            if( e.type == EventType.KeyDown )
            {
                switch( e.keyCode ) {
                    case KeyCode.LeftArrow: currentItemIndex--; e.Use(); break;
                    case KeyCode.RightArrow: currentItemIndex++; e.Use(); break;
                }
            }
            #endregion Check user keys

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();

            #region Draw original (selected) sprite image
            GUILayout.Label( $"SELECTED IMAGE", styleTitle );
            rect = EditorGUILayout.GetControlRect( false, 120 );
            //GUIUtil.DrawRect( rect, Color.gray );
            DrawImage( rect, selectedItem, null, spritesList );
            #endregion Draw original sprite image

            #region Draw all similar images
            if( similarSpritesToSelected != null )
            {
                int similarCount = viewMode == ViewMode.ViewDuplicateNames ? similarSpritesToSelected.Count-1 : similarSpritesToSelected.Count;
                var viewModeName = viewMode == ViewMode.ViewDuplicateNames ? "IMAGES WITH SAME NAME" : "VISUALLY SIMILAR IMAGES";
                GUILayout.Label( $"\n{viewModeName} ({similarCount})", styleTitle );   // -1, since seleceted image is also on this list


#if USE_TABLE_FOR_DRAWING
                if( similarSpritesToSelected.Count > 12 )        // If more than 12 items, then use DrawTable which works much faster
                {
                    // Advanced: use DrawTable to draw items
                    // That way, only visible items are drawn, and table can have 1000s of items and will still work blazingly fast
                    rect = GUIUtil.GetRectToFillWindow( 100 * similarSpritesToSelected.Count );

                    int indexOfSelectedItem = similarSpritesToSelected.IndexOf( selectedItem );
                    var dataProvider = new GenericDataProvider() {
                        numberOfRows = similarSpritesToSelected.Count - 1,
                        getData = (row) => new object[] { similarSpritesToSelected[indexOfSelectedItem >= 0 && row >= indexOfSelectedItem ? row+1 : row] },  // Skip showing selectedItem
                        header = new string[] { "SIMILAR IMAGES" },
                        columnWidths = new float[] { windowWidth },
                    };
                    GUIUtil.DrawTable( rect, dataProvider, ref scrollPosition,
                        backgroundColor: Color.clear, drawHeader: false, trimCellWidthsGoingOverVisibleArea: true, drawGrid: false,
                        customRowHeight: 104,
                        customDrawCell: ( rt, data ) => DrawImage( rt, data as SpriteItem, selectedItem, spritesList ) );
                } else
#endif
                {
                    // Draw all items, using standard GUI controls
                    scrollPosition = EditorGUILayout.BeginScrollView( scrollPosition );
                    foreach( var item in similarSpritesToSelected )
                    {
                        if( item == selectedItem ) continue;
                        rect = EditorGUILayout.GetControlRect( false, 100 );
                        DrawImage( rect, item, selectedItem, spritesList );
                        GUILayout.Space( 4 );
                    }
                    EditorGUILayout.EndScrollView();
                }
            }
            #endregion Draw all similar images

            GUILayout.EndVertical();

            DrawSearchResults( windowWidth * 0.4f );

            GUILayout.EndHorizontal();
        }

        private void DrawImage( Rect rect, SpriteItem item, SpriteItem comparedTo, List<SpriteItemOfInterest> spritesList )
        {
            if( item == null ) return;
            if( item.sprite == null ) item.LoadSprite();
            if( comparedTo != null ) GUIUtil.FillRect( rect, colItemBg );
            GUIUtil.DrawRect( rect, Color.black );

            var rectMenu = rect.AlignRight( 140 ).Expand(-1);
            var rectLeft = rect.AlignLeft( rect.width - rectMenu.width );

            #region Draw sprite + clickable button over it
            var rectImageArea = rectLeft.AlignLeft( rectLeft.width / 3f );
            var imgHeight = rectImageArea.height;
            var imgWidth = rectImageArea.height * (item.size.x / item.size.y);
            if( imgWidth > rectImageArea.width ) {
                imgWidth = rectImageArea.width;
                imgHeight = rectImageArea.width * (item.size.y / item.size.x);
            }
            //Debug.Log( $"X,Y: {imgWidth}x{imgHeight} (max: {rectImageArea.size}" );
            var rectImage = rectImageArea.AlignLeft( imgWidth ).AlignMiddle( imgHeight );
            rectImageArea.width = imgWidth;
            GUIUtil.DrawCheckeredRect( rectImage );            // Draw sprite bg
            GUIUtil.DrawGUISprite( rectImage, item.sprite );       // Draw sprite
            GUIUtil.DrawRect( rectImage, item.isOutsideProject ? Color.red : Color.black, item.isOutsideProject ? 2 : 1 ); // Draw border
            if( !item.isOutsideProject ) GUIUtil.DrawLabel( rectImageArea, "Click to select", styleImageText, Color.white, Color.black );

            var imageOverlay = item.path.StartsWith( UNUSED_FOLDER ) ? "MOVED TO\nUNUSED"
                : item.path.StartsWith( TEXTUREPACKER_FOLDER ) ? "MOVED TO\nTEXTUREPACKER"
                : item.path == TRASH_FOLDER ? "MOVED TO\nTRASH"
                : null;
            if( imageOverlay != null )  // Draw rotated text over image
            {
                var matrixBackup = GUI.matrix;
                GUIUtility.RotateAroundPivot( -30, rectImage.center );
                GUIUtil.DrawLabel( rectImage, imageOverlay, styleUnusedText, Color.red, Color.black );
                GUI.matrix = matrixBackup;
            }


            // Draw button over image
            if( !item.isOutsideProject && GUIUtil.TransparentButton( rectImageArea ) ) {
                AssetUtil.PingObjectInInspector( item.sprite );
                //Selection.activeObject = item.sprite;   // Select sprite in inspector
            }
            #endregion Draw sprite

            #region Draw sprite info
            var colSize = comparedTo == null ? "white"
                : comparedTo.size == item.size ? "green"
                : "yellow";
            var countDiffBits = comparedTo != null ? MathUtil.CountDifferentBits( item.averageHash, comparedTo.averageHash ) : 0;
            var percentSimilar = 100f - countDiffBits/64f * 100f;
            var colSimilar = percentSimilar >= 100f ? "green"
                : percentSimilar > 0.9f ?"yellow"
                : "red";

            // Print size & name of sprite
            var rectInfo = rectLeft.AddXMin( rectImage.width + 8 ).AddYMin( 4 );
            var label = $"<b><size=14>{item.name}</size></b>{(item.isOutsideProject ? "\t<color=red>[OUTSIDE PROJECT]</color>" : "")}\n"
                        + $"<b><color={colSize}>{item.size.x:0.#}x{item.size.y:0.#}</color></b>";
            if( comparedTo != null ) label += $"\nSimilarity: <b><color={colSimilar}>{percentSimilar:0.##}%</color></b>{(comparedTo.realHash == item.realHash ? " IDENTICAL ✓" : "")}";

            // Print Path
            //GUILayout.Label( $"<b>{item.objectsInAssetFile}</b> assets inside {item.path}", styleLabel );
            label += $"\n\n<b>{item.objectsInAssetFile}</b> assets inside file:\n{item.path}";


            //GUIUtil.DrawLabel( rectInfo.AddYMin( 4 ), label, styleLabel, Color.white, Color.black );
            GUI.Label( rectInfo, label, styleLabel );
            #endregion Draw sprite info

            // Draw button commands
            rectMenu.height = 20;

            #region [Button] Search for Sprite usage
            if( !item.isOutsideProject )
            {
                var isCurrentItemShowingSearchResults = usageSearchResults != null && item == searchedItemUsage;
                GUI.contentColor = isCurrentItemShowingSearchResults ? Color.green : Color.white;
                if( GUI.Button( rectMenu, "Search for usage" + (isCurrentItemShowingSearchResults ? " >" : "") ) )
                {
                    searchedItemUsage = item;
                    var mainObj = AssetDatabase.LoadMainAssetAtPath( AssetDatabase.GetAssetPath(searchedItemUsage.sprite) );
                    usageSearchResults = SearchUtil.SearchAssetReferences( item.sprite == mainObj 
                        ? new Object[] { searchedItemUsage.sprite }                 // Our sprite is main object, search only for it
                        : new Object[] { mainObj, searchedItemUsage.sprite } );     // Search for main asset (Texture2D) along with our Sprite
                    item.searchResultsCount = usageSearchResults.Count;
                } rectMenu.y += rectMenu.height + 4;
                GUI.contentColor = origContentCol;
            }
            #endregion [Button] Search for Sprite usage

            #region [Button] Move sprite to other folders - or back. Or to trash.
            if( !item.path.StartsWith( TRASH_FOLDER ) && item.objectsInAssetFile <= 2 )     // We don't want to move whole sprite atlases, only single sprites
            {
                GUI.backgroundColor = Color.red;
                if( GUI.Button( rectMenu, new GUIContent( "Move to...", "Moves sprite to different folder, or to trash" ) ) )
                {            
                    var menu = new GenericMenu();
                    var isInUnusedFolder = item.path.StartsWith( UNUSED_FOLDER );
                    menu.AddItem( new GUIContent( !isInUnusedFolder ? "Move to UNUSED folder" : "Move back from UNUSED folder"), false, () => {
                        AssetUtil.MoveAssetTo( item, isInUnusedFolder ? MoveToTarget.FromUnusedFolder : MoveToTarget.ToUnusedFolder );
                    } );
                    var isInTexturePacker = item.path.StartsWith( TEXTUREPACKER_FOLDER );
                    menu.AddItem( new GUIContent( isInTexturePacker ? "Move back from TexturePacker folder" : "Move to TexturePacker folder" ), false, () => {
                        AssetUtil.MoveAssetTo( item, isInTexturePacker ? MoveToTarget.FromTexturePacker : MoveToTarget.ToTexturePacker );
                    } );
                    menu.AddItem( new GUIContent( "Move sprite to TRASH" ), false, () => {
                        AssetUtil.MoveAssetTo( item, MoveToTarget.ToTrash );
                    } );
                    menu.AddItem( new GUIContent( "Move to folder..." ), false, () => {
                        var newFilename = EditorUtility.SaveFilePanel( $"Move {item.name} to folder", lastUsedDirectory, Path.GetFileNameWithoutExtension( item.path ), Path.GetExtension( item.path ).Substring(1) );
                        if( string.IsNullOrEmpty( newFilename ) ) return;
                        AssetUtil.MoveAssetTo( item, MoveToTarget.CustomFolder, newFilename );
                        lastUsedDirectory = Path.GetFullPath( newFilename );
                    } );

                    // Show Context DropDown menu
                    menu.DropDown( new Rect( Event.current.mousePosition, Vector2.zero ) );
                }
                rectMenu.y += rectMenu.height + 2;
                GUI.backgroundColor = origBgColor;
            }
            #endregion [Button] Move sprite to UNUSED folder

            if( comparedTo != null && !item.isOutsideProject )
            {
                #region [Button] Replace all references to original object with this sprite
                void ReplaceSprite( SearchMatch res )
                {
                    Debug.Assert( res.Value == comparedTo.sprite, $"Changing some other object? Expecting {comparedTo.sprite}, got {res.Value}!" );
                    res.ChangeValue( item.sprite ); // Change ref from old sprite to new sprite
                }
                GUI.backgroundColor = Color.red;
                if( GUI.Button( rectMenu, new GUIContent( "REPLACE selected", $"Replaces all references to selected Sprite {comparedTo.name} with this Sprite." ) ) )
                {
                    if( EditorUtility.DisplayDialog( "Replace selected image", $"This is going to replace all references from\n\n{item.path}\n   to\n{comparedTo.path}\n\nAre you sure?", "OK", "Cancel" ) )
                    {
                        SearchUtil.SearchAssetReferences( new Object[] { comparedTo.sprite }, ReplaceSprite );
                        AssetDatabase.SaveAssets();
                        //MoveAssetTo( comparedTo, comparedTo.path.StartsWith(UNUSED_FOLDER) );
                    }
                }
                GUI.backgroundColor = origBgColor;
                rectMenu.y += rectMenu.height + 4;
                #endregion [Button] Replace all references to original object with this sprite

                #region [Button] Select current image - but only if it appears in search!
                if( !searchOnlySingleSprites || item.objectsInAssetFile <= 2 )
                {
                    GUI.backgroundColor = new Color(0.5f, 1f, 0.5f);
                    if( GUI.Button( rectMenu.AlignRight( rectMenu.width/2 ), new GUIContent( "Select", $"Selects this image" ) ) )
                    {
                        // Find current item on the list
                        for( int idx = 0; idx < spritesList.Count; idx++ ) {
                            if( spritesList[idx].item.sprite != item.sprite ) continue;
                            // Found current item on the list, select it!
                            currentItemIndex = idx;
                            break;
                        }
                    }
                    GUI.backgroundColor = origBgColor;
                    rectMenu.y += rectMenu.height + 4;
                }
                #endregion [Button] Select current image
            }


            if( item.isOutsideProject ) GUIUtil.DrawRect( rect, Color.red, 2f );   // Red border for images outside the project
            if( comparedTo == null ) GUIUtil.DrawRect( rect, Color.green, 2f );    // Green border for currently selected item (which is not compared to anything here)
        }

        private void DrawSearchResults( float maxWidth )
        {
            if( usageSearchResults == null ) return;

            var rect = EditorGUILayout.BeginVertical( EditorStyles.helpBox, GUILayout.MaxWidth(maxWidth), GUILayout.Width( maxWidth ), GUILayout.ExpandWidth(false) );

            #region Close Search results window
            GUILayout.Space( 4 );
            if( GUI.Button( rect.AlignRight( 60 ).SetHeight( 16 ), "Close" ) )      // Close Search results
            {
                usageSearchResults = null;
                searchedItemUsage = null;
            }
            #endregion Close Search results window

            var isClicked = GUILayout.Button( $"Search results ({usageSearchResults.Count})", styleTitle );
            isClicked |= GUILayout.Button( $" for <b><size=14>{searchedItemUsage.sprite}</size></b>"
                                           + $"\n    @ {StrUtil.WrapString( searchedItemUsage.path, styleTitle, maxWidth-50, "\n\t", new char[] { '/', '\\' } )}", styleLabel );
            if( isClicked ) AssetUtil.PingObjectInInspector( searchedItemUsage.sprite );

            searchScrollPos = EditorGUILayout.BeginScrollView( searchScrollPos );

            maxWidth -= 20;
            void DrawResults( bool directRefOnly )
            {
                int count = 0;
                foreach( var res in usageSearchResults )
                {
                    if( res.referencedBy.SafeIsUnityNull() || res.searchedObject.SafeIsUnityNull() ) continue;  // Objects don't exist any more

                    if( (res.searchedObject == searchedItemUsage.sprite) != directRefOnly ) continue;

                    count++;
                    var title = $"- <b><color=white>{res.referencedBy.name}</color></b> ({res.referencedBy?.GetType()})";
                    if( res.referencedBy is Component )
                    {
                        var path = (res.referencedBy as Component).transform.GetTransformPath();
                        title += StrUtil.WrapString( $"\n    @ {path}", styleLabel, maxWidth - 50, "\n\t     ", new char[] { '/', '\\' } );
                    }
                    if( GUILayout.Button( title, styleLabel, GUILayout.MaxWidth( maxWidth ), GUILayout.Width( maxWidth ), GUILayout.ExpandWidth( false ) ) )
                    {
                        // Select object, if user clicks on it
                        AssetUtil.PingObjectInInspector( res.referencedBy );
                    }

                    GUIUtil.DrawRect( GUILayoutUtility.GetLastRect(), Color.black );
                }

                if( count == 0 ) GUILayout.Label( $"\t<b><color=white>NONE</color></b>", styleTitle );
            }

            // Direct references to Sprite
            GUILayout.Label( $"\n<color=yellow>Direct references to Sprite:</color>", styleTitle );
            DrawResults( true );

            // Indirect references (to Texture)
            GUILayout.Label( $"\n<color=yellow>References to main asset (Texture):</color>", styleTitle );
            DrawResults( false );
            EditorGUILayout.EndScrollView();

            GUILayout.EndVertical();
        }
    
        private void SetSearchType( ViewMode searchType, SpriteItem selectedItem )
        {
            viewMode = searchType;
            if( selectedItem == null ) return;

            // Find exact selected item on the new list
            var spriteList = searchType == ViewMode.ViewDuplicateNames ? spritesWithDuplicateNames : visuallySimilarSprites;
            for( int idx = 0; spriteList != null && idx < spriteList.Count; idx++ )
            {
                if( spriteList[idx].item != selectedItem ) continue;
                currentItemIndex = idx;
                break;
            }
        }

        private void UnloadMemory()
        {
            // Unload all previously loaded sprites, where possible
            if( allSprites != null ) foreach( var sprite in allSprites )
            {
                if( sprite == null || sprite.sprite == null ) continue;
                if( sprite.isOutsideProject ) {
                    Debug.Assert( !sprite.sprite.IsAsset(), $"Item {sprite.name}/{sprite.path} is Unity Asset, it should be outside the project!" );
                    DestroyImmediate( sprite.sprite.texture, true );
                }
                sprite.sprite = null;
            }
            allSprites = null;
            spritesWithDuplicateNames = null;
            visuallySimilarSprites = null;
            usageSearchResults = null;
            searchedItemUsage = null;

            // Try to force garbage collector
            GC.Collect();
            Resources.UnloadUnusedAssets();
        }

        private void SearchProjectForSprites()
        {
            var searchingInFolders = foldersToSearch.Count > 0;
            var spritesByName = new Dictionary<string, List<SpriteItem>>();

            UnloadMemory();

            allSprites = new List<SpriteItem>();

            // Clear previous usage search results
            usageSearchResults = null;
            searchedItemUsage = null;

            #region - Search for all Sprite assets
            // Find all Texture assets in the project
            EditorUtility.DisplayProgressBar( "Find duplicate images in Project", "Searching for all Sprites in project...", 0 );
            bool forceBreak = false;
            var textureGUIDs = AssetDatabase.FindAssets( "t:Texture" );
            for( int idx = 0; idx < textureGUIDs.Length && !forceBreak; idx++ )
            {
                EditorUtility.DisplayProgressBar( "Find duplicate images in Project", $"Processing project texture {idx+1} / {textureGUIDs.Length} --- {allSprites.Count} sprites found", idx /(float)textureGUIDs.Length );

                // Find all Sprites inside Texture asset
                var path = AssetDatabase.GUIDToAssetPath( textureGUIDs[idx] );

                // Check if we should ignore this sprite by path
                if( ignoreSpritesInUnusedFolder && path.StartsWith( UNUSED_FOLDER ) ) continue;
                
                if( path.StartsWith("Packages/")) continue; // Ignore packages, since they are read-only
                if( path.StartsWith("Assets/Plugins")) continue; // Ignore Plugins

                var objectsInAsset = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach( var assObj in objectsInAsset )
                {
                    if( forceBreak ) break;

                    var sprite = assObj as Sprite;
                    if( sprite == null ) continue;

                    // Check if sprite name starts with proper prefix
                    if( !string.IsNullOrEmpty( requiredSpriteNamePrefix ) && !sprite.name.StartsWith( requiredSpriteNamePrefix ) ) continue;


                    var n = new SpriteItem( sprite, path, objectsInAsset.Length );
                    if( !spritesByName.TryGetValue( sprite.name, out var list ) ) {
                        list = new List<SpriteItem>();
                        spritesByName[sprite.name] = list;
                    }
                    list.Add( n );
                    allSprites.Add( n );

// DEBUG - stop after 1st duplicate image
//                if( list.Count > 1 ) forceBreak = true;
                }
            }
            #endregion - Search for all Sprite assets

            #region - Find duplicate Sprites with the same name
            spritesWithDuplicateNames = new List<SpriteItemOfInterest>();
            foreach( var spriteName in spritesByName.Keys )
            {
                var list = spritesByName[spriteName];
                if( list.Count == 1 && !searchingInFolders ) continue; // Sprite has unique name, so skip it (unless we're searching in folders directly)

                foreach( var sprite in list )
                {
                    if( searchingInFolders ) {  // Mode where it adds all images which are in a folder(s)
                        if( !foldersToSearch.Any( f => sprite.path.StartsWith( f ) ) ) continue;
                    }
                    // Filter out non-atlas sprites
                    if( searchOnlySingleSprites && sprite.objectsInAssetFile > 2 ) continue;   // Sprite is already part of atlas


                    // Add object to list of duplicate names
                    spritesWithDuplicateNames.Add( new SpriteItemOfInterest( sprite, list ) );
                }
            }
            #endregion Find duplicate Sprites with the same name

            #region - Process whole TexturePacker folder
            if( searchInTexturePackerFolder )
            {
                var allPNGs = Directory.GetFiles( "Assets/.TexturePackerAssets", "*.png", SearchOption.AllDirectories );
                //Debug.Log( $"Found {allPNGs} textures" );
                for( int idx = 0; idx < allPNGs.Length; idx++ )
                {
                    EditorUtility.DisplayProgressBar( "Find duplicate images in TexturePacker folder", $"Processing TexturePacker folder: {idx + 1} / {allPNGs.Length} PNGs loaded", idx / (float)allPNGs.Length );
                    var pngFn = allPNGs[idx];

                    Texture2D tex = new Texture2D(2, 2);
                    tex.LoadImage( File.ReadAllBytes( pngFn ) );
                    tex.name = Path.GetFileNameWithoutExtension( pngFn );
                    var rect = new Rect( 0, 0, tex.width, tex.height );
                    var sprite = Sprite.Create( tex, rect, new Vector2( 0.5f, 0.5f ), 100 );
                    sprite.name = tex.name;

                    var n = new SpriteItem( sprite, pngFn, 2 ) {
                        name = sprite.name,
                        sprite = sprite,
                        isOutsideProject = true
                    };
                    if( spritesByName.TryGetValue( sprite.name, out var list ) ) {  // Add to Duplicate Names list, only if sprite with that name already exists
                        spritesByName[sprite.name].Add( n );
                    }
                    allSprites.Add( n );
                }
            }
            #endregion - Process whole TexturePacker folder

            #region - Create lists of visually similar sprites
            visuallySimilarSprites = new List<SpriteItemOfInterest>();
            foreach( var sprite in allSprites )
            {
                if( searchingInFolders ) {  // Mode where it adds all images which are in a folder(s)
                    if( !foldersToSearch.Any( f => sprite.path.StartsWith( f ) ) ) continue;
                }
                if( searchOnlySingleSprites && sprite.objectsInAssetFile > 2 ) continue;   // Sprite is already part of atlas
                if( sprite.isOutsideProject ) continue; // Don't find duplicates for images which are outside the project

                // Object added, now find similar images to it
                var similarList = new List<(int diff, SpriteItem item)>();
                foreach( var sprite2 in allSprites )
                {
                    if( sprite == sprite2 ) continue;
                    if( !sprite.SimilarTo( sprite2, maxVisualDifferenceBits, out var diffBits ) ) continue;

                    similarList.Add( (diffBits, sprite2) );
                }
                similarList.OrderBy( i => i.diff );

                if( similarList.Count > 0 ) visuallySimilarSprites.Add( new SpriteItemOfInterest( sprite, similarList.Select( i => i.item ).ToList() ) );
            }
            #endregion Create lists of visually similar sprites

            // Finished!
            EditorUtility.ClearProgressBar();
        }
    }
}

