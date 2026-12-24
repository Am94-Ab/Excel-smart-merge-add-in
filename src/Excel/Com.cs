using System;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SmartMerge
{
    /// <summary>
    /// استدعاء Excel دون مكتبات خاصة بإصدار معين. الثقافة ثابتة على en-US لأن Excel
    /// يرفض بعض الاستدعاءات إذا اختلفت لغة ويندوز الإقليمية عن لغة Office.
    /// </summary>
    internal static class Com
    {
        private static readonly CultureInfo Culture = new CultureInfo("en-US");
        public static readonly object Missing = Type.Missing;

        public static object Get(object target, string name, params object[] args)
        {
            return Invoke(target, name, BindingFlags.GetProperty | BindingFlags.InvokeMethod, args);
        }

        public static void Set(object target, string name, object value)
        {
            Invoke(target, name, BindingFlags.SetProperty, new object[] { value });
        }

        public static int Int(object target, string name) { return Convert.ToInt32(Get(target, name), CultureInfo.InvariantCulture); }
        public static string Str(object target, string name) { return Convert.ToString(Get(target, name), CultureInfo.InvariantCulture); }
        public static bool Bool(object target, string name) { return Convert.ToBoolean(Get(target, name), CultureInfo.InvariantCulture); }

        private static object Invoke(object target, string name, BindingFlags flags, object[] args)
        {
            try { return target.GetType().InvokeMember(name, flags, null, target, args, Culture); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }
    }
}
