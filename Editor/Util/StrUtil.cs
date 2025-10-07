using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class StrUtil
    {
        public static string RemoveColorRichTextTags( string str ) => Regex.Replace( str, @"\<(\/)?color(=""?#?\w+""?)?\>", "" );
        
        public static IEnumerable<string> SplitToEqualChunks( string str, int maxChunkSize, char[] wantedSeparators )
        {
            // From https://stackoverflow.com/a/1450889/1111634
            int maxOffset = maxChunkSize / 3;
            for( int i = 0; i < str.Length; ) {
                int splitLen = maxChunkSize;
                if( i + splitLen >= str.Length - i ) splitLen = str.Length - i; // Reached end-of-string in this segment
                else {
                    // Will have to split string, search back until we come to one of wanted separators to split on
                    while( !wantedSeparators.Contains( str[i + splitLen] ) && splitLen > maxOffset ) {
                        splitLen--;
                    }
                }

                yield return str.Substring( i, splitLen );
                i += splitLen;
            }
        }

        public static string WrapString( string str, GUIStyle style, float maxWidth, string joinSeparator, char[] wantedSeparators )
        {
            var size = style.CalcSize( new GUIContent(str) );
            size = style.CalcScreenSize( size );
            if( size.x > maxWidth )
            {   // Break path into multiple lines, if it's too long
                var chunkSize = Mathf.RoundToInt( str.Length / (size.x / maxWidth) );
                str = string.Join( joinSeparator, SplitToEqualChunks( str, chunkSize, wantedSeparators ) );
            }
            return str;
        }
        
    }
}