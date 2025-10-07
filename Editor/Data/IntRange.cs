using System;
using UnityEngine;

namespace NightRider.AssetOptimizer.Data
{
    [Serializable]
    public struct IntRange
    {
        public int min;
        public int max;

        public IntRange( int val ) { min = max = val; }
        public IntRange( int Min, int Max ) { min = Min; max = Max; }

        public int RandomValue => UnityEngine.Random.Range( min, max + 1 ); // int has to have +1, float doesn't

        public int length => max - min;
        public int middle => min + (max - min) / 2;

        public float Percent => max == 0 ? 0 : min / (float)max;

        public int Lerp( float percent ) => Mathf.RoundToInt( Mathf.Lerp( min, max, percent ) );


        public static explicit operator IntRange( int val ) { return new IntRange( val ); }
        public static IntRange operator +( IntRange left, IntRange right ) { return new IntRange( left.min + right.min, left.max + right.max ); }
        public static IntRange operator *( IntRange left, int val ) { return new IntRange( left.min * val, left.max * val ); }

        // Comparison operators
        public static bool operator ==( IntRange left, IntRange right ) { return left.min == right.min && left.max == right.max; }
        public static bool operator !=( IntRange left, IntRange right ) { return left.min != right.min || left.max != right.max; }
        public override bool Equals( object obj )
        {
            if( !(obj is IntRange) ) return false;
            var range = (IntRange)obj;
            return min == range.min && max == range.max;
        }
        public override int GetHashCode()
        {
            var hashCode = -897720056;
            hashCode = hashCode * -1521134295 + min.GetHashCode();
            hashCode = hashCode * -1521134295 + max.GetHashCode();
            return hashCode;
        }
    }
}