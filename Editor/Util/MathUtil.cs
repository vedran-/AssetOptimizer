namespace NightRider.AssetOptimizer.Util
{
    public static class MathUtil
    {
        public static int CountDifferentBits( ulong val1, ulong val2 )
        {
            var diff = val1 ^ val2;        // XOR - result will be only different bits
            int countDiffBits = 0;
            while( diff != 0 )
            {
                countDiffBits++;
                diff &= diff - 1;
            }
            return countDiffBits;
        }
    }
}