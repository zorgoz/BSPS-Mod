using System;
using System.Reflection;
using HarmonyLib;

namespace PlayStream
{
    internal static class PlayStreamReflection
    {
        internal static T Read<T>(object instance, Type declaringType, string fieldName) where T : class
        {
            if (instance == null)
                return null;
            var field = AccessTools.Field(declaringType, fieldName);
            if (field == null)
                throw new MissingFieldException(declaringType.FullName, fieldName);
            return field.GetValue(instance) as T;
        }
    }
}
