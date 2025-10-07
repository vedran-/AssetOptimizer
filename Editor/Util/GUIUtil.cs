using System;
using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class GUIUtil
    {
        #region [Line] DrawHorizontalLine()
        public static void DrawHorizontalLine( float x, float y, float width, Color color, float thickness = 1 ) => FillRect( new Rect( x, y-thickness/2f, width, thickness ), color );
        #endregion DrawHorizontalLine()
        #region [Line] DrawVerticalLine()
        public static void DrawVerticalLine( float x, float y, float height, Color color, float thickness = 1 ) => FillRect( new Rect( x - thickness / 2f, y, thickness, height ), color );
        #endregion DrawVerticalLine()

        #region [Rect] DrawRect()
        public static void DrawRect( Rect rect, Color color, float thickness = 1f )
        {
            DrawHorizontalLine( rect.x, rect.yMin, rect.width, color, thickness );
            DrawHorizontalLine( rect.x, rect.yMax, rect.width, color, thickness );
            DrawVerticalLine( rect.xMin, rect.y, rect.height, color, thickness );
            DrawVerticalLine( rect.xMax, rect.y, rect.height, color, thickness );
        }
        #endregion DrawRect()
        #region [Rect] FillRect()
        private static readonly Texture2D drawRectBackgroundTexture = Texture2D.whiteTexture;
        public static readonly GUIStyle drawRectTextureStyle = new GUIStyle { normal = new GUIStyleState { background = drawRectBackgroundTexture } };
        public static void FillRect( Rect rect, Color color, GUIContent content = null )
        {
            var backgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box( rect, content ?? GUIContent.none, drawRectTextureStyle );
            GUI.backgroundColor = backgroundColor;
        }
        #endregion FillRect()
        
        #region DrawGUISprite()
        // from https://forum.unity.com/threads/drawing-a-sprite-in-editor-window.419199/#post-3059891
        public static void DrawGUISprite( Rect position, Sprite sprite, bool keepAspectRation = true )
        {
            if( sprite == null || sprite.texture == null )
            {
                //Log.Warning( "DrawGUISprite: Sprite or sprite texture is null!" );
                return;
            }
            Vector2 fullSize = new Vector2( sprite.texture.width, sprite.texture.height );
            Vector2 size = new Vector2( sprite.textureRect.width, sprite.textureRect.height );

            Rect coords = sprite.textureRect;
            coords.x /= fullSize.x;
            coords.width /= fullSize.x;
            coords.y /= fullSize.y;
            coords.height /= fullSize.y;

            if( keepAspectRation )
            {
                Vector2 ratio;
                ratio.x = position.width / size.x;
                ratio.y = position.height / size.y;
                float minRatio = Mathf.Min( ratio.x, ratio.y );

                Vector2 center = position.center;
                position.width = size.x * minRatio;
                position.height = size.y * minRatio;
                position.center = center;
            }

            GUI.DrawTextureWithTexCoords( position, sprite.texture, coords );
        }
        #endregion DrawGUISprite()

        #region [Label] DrawLabel() - draws with shadow too
        public static void DrawLabel( Rect rect, string text, GUIStyle guiStyle, Color textColor, Color? shadowColor, Action<string> setCellValue = null )
        {
            var origContentColor = GUI.contentColor;

            // If we can set value of the cell - show TextField so user can edit the value
            if( setCellValue != null )
            {
                var origColor = GUI.color;
                GUI.color = textColor;                
                var newText = GUI.TextField( rect, text, guiStyle );
                if( newText != text ) setCellValue( newText );
                GUI.contentColor = origContentColor;
                GUI.color = origColor;

                // Draw small gray rectangle, so user will know that this field is editable
                rect = rect.Grow( -1, -1, -1, -1 );
                //rect.width = rect.height = 2;
                DrawRect( rect, Color.gray );
                return;
            }

            if( shadowColor.HasValue )
            {
                // Draw shadow
                rect.x += 1f; rect.y += 0.5f;
                GUI.contentColor = shadowColor.Value;
                var txtNoColor = StrUtil.RemoveColorRichTextTags( text );
                GUI.Label( rect, txtNoColor, guiStyle );
                // Draw text
                rect.x -= 1f; rect.y -= 0.5f;
                GUI.contentColor = textColor;
                GUI.Label( rect, text, guiStyle );
            } else {
                // Draw normal text
                GUI.contentColor = textColor;
                GUI.Label( rect, text, guiStyle );
            }

            GUI.contentColor = origContentColor;
        }
        #endregion DrawLabel()
        
        #region [Window GUI] GetRectToFillWindow()
        /// <summary>
        /// Gets size of Rect, which would fill all available window space, to bottom of window.
        /// It uses a trick - ScrollView always fills window
        /// </summary>
        /// <param name="minHeight"></param>
        /// <returns></returns>
        public static Rect GetRectToFillWindow( float minHeight )
        {
            var wasEnabled = GUI.enabled;
            GUI.enabled = false;
            var lastRect = GUILayoutUtility.GetLastRect();
            var startPosY = lastRect.yMax;
            var scrollPosition = Vector2.zero;

            // Create ScrollView
            GUILayout.BeginScrollView( scrollPosition, GUIStyle.none, GUIStyle.none );
            // Fill scroller to max height
            GUILayoutUtility.GetRect( lastRect.width, minHeight );
            GUILayout.EndScrollView();

            // Now get rect with height=0, and we'll use its position to know where is bottom of the screen
            var rect = GUILayoutUtility.GetRect( lastRect.width, 0 );
            rect.yMin = startPosY;
            GUI.enabled = wasEnabled;
            return rect;
        }
        #endregion GetRectToFillWindow()
        
        public static void DrawCheckeredRect( Rect rect, float xSize = 10, float ySize = 10, Color? color = null, float colorFactorTowardsWhite = 0.5f )
        {
            Color col1 = color ?? Color.gray;
            Color col2 = Color.Lerp( col1, Color.white, colorFactorTowardsWhite ).WithAlpha( col1.a );
            UnityEditor.EditorGUI.DrawRect( rect, col1 );

            for( int y = 0; y < rect.height / ySize; y++ )
            {
                for( int x = 0; x < rect.width / xSize; x++ )
                {
                    if( ((x ^ y) & 1) != 0 ) continue;
                    var r = new Rect( rect.xMin + x * xSize, rect.yMin + y * ySize, xSize, ySize );
                    if( r.xMax > rect.xMax ) r.xMax = rect.xMax;
                    if( r.yMax > rect.yMax ) r.yMax = rect.yMax;
                    UnityEditor.EditorGUI.DrawRect( r, col2 );
                }
            }
        }
        
        #region [Button] TransparentButton()
        public static bool TransparentButton( Rect rect, string text = "" )
        {
            var origCol = GUI.color;
            GUI.color = Color.clear;
            var ret = GUI.Button( rect, text );
            GUI.color = origCol;
            return ret;
        }
        #endregion TransparentButton()
        #region [Button] ToggleButton()
        public static void ToggleButton( string text, bool isSet, Action<bool> onChanged )
        {
            var set = GUILayout.Toggle( isSet, text, GUI.skin.button );
            if( set != isSet ) onChanged?.Invoke( set );
        }
        #endregion ToggleButton()
        
        public static Color WithAlpha( this Color color, float alpha )
        {
            color.a = alpha;
            return color;
        }
    }
}