using System;
using UnityEngine;

namespace NightRider.AssetOptimizer.Util
{
    public static class ReflectionUtil
    {
        public static bool IsSubclassOfRawGeneric( Type generic, Type toCheck )
        {
            while( toCheck != null && toCheck != typeof( object ) )
            {
                var cur = toCheck.IsGenericType ? toCheck.GetGenericTypeDefinition() : toCheck;
                if( generic == cur ) return true;

                toCheck = toCheck.BaseType;
            }
            return false;
        }
        
        public static bool SafeIsUnityNull(this UnityEngine.Object obj)
        {
            return ((object)obj == null);
        }
        
        public static string GetTransformPath( this Transform transform )
        {
            string path = transform.name;
            while( transform.parent != null )
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }

        public static string GetRelativeTransformPath( Transform transform, Transform parent )
        {
            string path = transform.name;
            while( transform.parent != null && transform != parent && transform.parent != parent )
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }
    }
}