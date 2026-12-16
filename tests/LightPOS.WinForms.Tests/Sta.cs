using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace LightPOS.WinForms.Tests
{
    /// <summary>Helpers to drive legacy WinForms code from tests.</summary>
    internal static class Sta
    {
        /// <summary>
        /// Runs <paramref name="action"/> on a single-threaded apartment thread, which WinForms
        /// requires, and rethrows its exception. The legacy forms cannot be tested otherwise.
        /// </summary>
        public static void Run(Action action)
        {
            Exception? error = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception e) { error = e; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw new TargetInvocationException(error.Message, error);
        }

        /// <summary>
        /// Pumps window messages until <paramref name="condition"/> holds or the timeout ends.
        /// The legacy forms save on background threads that read controls of the UI thread.
        /// </summary>
        public static bool PumpUntil(Func<bool> condition, int timeoutMs = 10000)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.ElapsedMilliseconds > timeoutMs) return false;
                Application.DoEvents();
                Thread.Sleep(10);
            }

            return true;
        }

        public static T Field<T>(object owner, string name)
        {
            var field = owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingFieldException(owner.GetType().Name, name);
            return (T)field.GetValue(owner)!;
        }

        public static void Invoke(object owner, string method, params object[] args)
        {
            var target = owner.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingMethodException(owner.GetType().Name, method);
            target.Invoke(owner, args);
        }
    }
}
