using System;
using UnityEngine;

namespace FreyaCornell
{
    /// <summary>统一日志前缀，方便在 Player.log 里 grep "[Freya]"。</summary>
    internal static class FreyaLog
    {
        internal const string Tag = "[Freya] ";

        internal static void Info(string message)
        {
            Debug.Log(Tag + message);
        }

        internal static void Warn(string message)
        {
            Debug.LogWarning(Tag + message);
        }

        internal static void Error(string message, Exception e)
        {
            Debug.LogError(Tag + message + ": " + e);
        }
    }
}
