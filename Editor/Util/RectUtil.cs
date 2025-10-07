using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class RectUtil
    {
        public static Rect AddX(this Rect rect, float x)
        {
            rect.x += x;
            return rect;
        }
        public static Rect AddXMin(this Rect rect, float value)
        {
            rect.xMin += value;
            return rect;
        }
        public static Rect AddXMax(this Rect rect, float value)
        {
            rect.xMax += value;
            return rect;
        }
        public static Rect AddYMin(this Rect rect, float value)
        {
            rect.yMin += value;
            return rect;
        }

        public static Rect SetHeight(this Rect rect, float height)
        {
            rect.height = height;
            return rect;
        }

        public static Rect Expand(this Rect rect, float expand)
        {
            rect.x -= expand;
            rect.y -= expand;
            rect.height += expand * 2f;
            rect.width += expand * 2f;
            return rect;
        }
        public static Rect Expand(this Rect rect, float horizontal, float vertical)
        {
            rect.position -= new Vector2(horizontal, vertical);
            rect.size += new Vector2(horizontal, vertical) * 2f;
            return rect;
        }
 
        public static Rect Grow( this Rect rect, float left, float right, float top, float bottom )
        {
            rect.x -= left;
            rect.y -= top;
            rect.width += left + right;
            rect.height += top + bottom;
            return rect;
        }
        
        public static Rect AlignLeft(this Rect rect, float width)
        {
            rect.width = width;
            return rect;
        }
        public static Rect AlignMiddle(this Rect rect, float height)
        {
            rect.y = (float) ((double) rect.y + (double) rect.height * 0.5 - (double) height * 0.5);
            rect.height = height;
            return rect;
        }
        public static Rect AlignRight(this Rect rect, float width)
        {
            rect.x = rect.x + rect.width - width;
            rect.width = width;
            return rect;
        }
    }
}