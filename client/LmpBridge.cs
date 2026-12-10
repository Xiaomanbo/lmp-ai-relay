using System;
using System.Reflection;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 反射调用 LMP 客户端，避免客户端插件在编译期强依赖 LmpClient.dll。
    /// 消息不 relay：只发给服务端。
    /// </summary>
    internal static class LmpBridge
    {
        private static bool _initialized;
        private static object _system;
        private static MethodInfo _send;
        private static float _nextRetry;

        public static bool Send(string modName, byte[] data)
        {
            if (data == null || data.Length == 0) return false;

            if (!_initialized && Time.realtimeSinceStartup >= _nextRetry)
                Initialize();

            if (_send == null || _system == null) return false;

            try
            {
                if (_useNumBytes)
                    _send.Invoke(_system, new object[] { modName, data, data.Length, false });
                else
                    _send.Invoke(_system, new object[] { modName, data, false });
                return true;
            }
            catch (Exception)
            {
                _send = null;
                _system = null;
                _initialized = false;
                _nextRetry = Time.realtimeSinceStartup + 10f;
                return false;
            }
        }

        private static void Initialize()
        {
            _initialized = true;
            _nextRetry = Time.realtimeSinceStartup + 10f;

            var type = Type.GetType("LmpClient.Systems.ModApi.ModApiSystem, LmpClient");
            if (type == null) return;

            var singletonProperty = type.GetProperty(
                "Singleton",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

            if (singletonProperty != null)
                _system = singletonProperty.GetValue(null, null);

            if (_system == null)
            {
                var singletonField = type.GetField(
                    "Singleton",
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
                if (singletonField != null) _system = singletonField.GetValue(null);
            }

            if (_system == null)
            {
                foreach (var property in type.GetProperties(
                             BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy))
                {
                    if (property.PropertyType != type) continue;
                    _system = property.GetValue(null, null);
                    if (_system != null) break;
                }
            }

            _send = type.GetMethod(
                "SendModMessage",
                new[] { typeof(string), typeof(byte[]), typeof(bool) });
            if (_send == null)
            {
                var four = type.GetMethod(
                    "SendModMessage",
                    new[] { typeof(string), typeof(byte[]), typeof(int), typeof(bool) });
                if (four != null)
                {
                    _send = four;
                    _useNumBytes = true;
                }
            }
        }

        private static bool _useNumBytes;
    }
}
