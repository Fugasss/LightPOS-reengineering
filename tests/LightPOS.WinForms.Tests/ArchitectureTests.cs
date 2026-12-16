using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Windows.Forms;
using Xunit;

namespace LightPOS.WinForms.Tests
{
    /// <summary>
    /// The windows are passive views (SC6): they show data and raise events, and reach the rest of
    /// the application only through their presenter. The check reads every member that a form or
    /// control declares or calls, method bodies included.
    /// </summary>
    public sealed class ArchitectureTests
    {
        private static readonly string[] ForbiddenNamespaces =
        {
            "LightPOS.Data",
            "LightPOS.Infrastructure",
            "LightPOS.Core.Application",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.Data.Sqlite",
            "System.Net.Http",
        };

        [Fact]
        public void Windows_UseNoDataLayerHttpOrApplicationService()
        {
            var assembly = typeof(NickAc.LightPOS.Frontend.Forms.MainMenuForm).Assembly;
            var views = assembly.GetTypes().Where(t => typeof(Control).IsAssignableFrom(t) || IsNestedInControl(t)).ToList();
            Assert.NotEmpty(views);

            var violations = views.SelectMany(t => UsedTypes(t).Where(IsForbidden).Select(u => $"{t.FullName} uses {u.FullName}"))
                .Distinct()
                .ToList();

            Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        }

        /// <summary>
        /// S1 and S2: the legacy application deserialised a planted <c>nh.config</c> with
        /// <c>BinaryFormatter</c> and loaded payment plug-ins from every DLL in its folder through MEF.
        /// Both went with the legacy backend; this keeps them from coming back.
        /// </summary>
        [Fact]
        public void Application_LoadsNoPluginsAndUsesNoBinaryFormatter()
        {
            var assemblies = new[]
            {
                typeof(NickAc.LightPOS.Frontend.Forms.MainMenuForm).Assembly,
                typeof(LightPOS.Core.Domain.Permissions).Assembly,
                typeof(LightPOS.Data.DataServiceCollectionExtensions).Assembly,
                typeof(LightPOS.Infrastructure.SystemClock).Assembly,
                typeof(LightPOS.Presentation.INavigator).Assembly,
            };
            string[] forbiddenTypes =
            {
                "System.Runtime.Serialization.Formatters.Binary.BinaryFormatter",
                "System.Runtime.Serialization.NetDataContractSerializer",
                "System.Runtime.Serialization.Formatters.Soap.SoapFormatter",
            };

            var references = assemblies.SelectMany(a => a.GetReferencedAssemblies().Select(r => $"{a.GetName().Name} references {r.Name}"))
                .Where(r => r.EndsWith("System.ComponentModel.Composition", StringComparison.Ordinal) || r.Contains(" references System.Composition", StringComparison.Ordinal));
            var uses = assemblies.SelectMany(a => a.GetTypes())
                .SelectMany(t => UsedTypes(t).Where(u => forbiddenTypes.Contains(u.FullName)).Select(u => $"{t.FullName} uses {u.FullName}"));

            var violations = references.Concat(uses).Distinct().ToList();
            Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
        }

        [Fact]
        public void TheCheck_FindsAForbiddenCallInAMethodBody()
        {
            var used = UsedTypes(typeof(ForbiddenUsage)).ToList();

            Assert.Contains(used, t => t == typeof(System.Net.Http.HttpClient));
        }

        private static bool IsNestedInControl(Type type) =>
            type.DeclaringType is { } outer && (typeof(Control).IsAssignableFrom(outer) || IsNestedInControl(outer));

        private static bool IsForbidden(Type type) =>
            type.Namespace is { } ns && ForbiddenNamespaces.Any(f => ns == f || ns.StartsWith(f + ".", StringComparison.Ordinal));

        private static IEnumerable<Type> UsedTypes(Type type)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            if (type.BaseType != null) yield return type.BaseType;
            foreach (var i in type.GetInterfaces()) yield return i;
            foreach (var f in type.GetFields(all)) yield return f.FieldType;
            foreach (var p in type.GetProperties(all)) yield return p.PropertyType;
            foreach (var e in type.GetEvents(all)) if (e.EventHandlerType != null) yield return e.EventHandlerType;

            var methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all));
            foreach (var method in methods)
            {
                foreach (var p in method.GetParameters()) yield return p.ParameterType;
                if (method is MethodInfo m) yield return m.ReturnType;
                foreach (var used in TypesInBody(method)) yield return used;
            }
        }

        private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (OpCode)f.GetValue(null)!)
            .ToDictionary(o => o.Value);

        private static IEnumerable<Type> TypesInBody(MethodBase method)
        {
            var il = method.GetMethodBody()?.GetILAsByteArray();
            if (il == null) yield break;

            var typeArguments = method.DeclaringType?.IsGenericType == true ? method.DeclaringType.GetGenericArguments() : null;
            var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
            var position = 0;
            while (position < il.Length)
            {
                short value = il[position++];
                if (value == 0xFE) value = (short)(0xFE00 | il[position++]);
                var opCode = OpCodesByValue[value];
                var size = OperandSize(opCode.OperandType, il, position);
                if (opCode.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
                {
                    var member = method.Module.ResolveMember(BitConverter.ToInt32(il, position), typeArguments, methodArguments);
                    switch (member)
                    {
                        case Type t: yield return t; break;
                        case FieldInfo f: yield return f.DeclaringType!; yield return f.FieldType; break;
                        case MethodBase m:
                            if (m.DeclaringType != null) yield return m.DeclaringType;
                            if (m is MethodInfo mi) yield return mi.ReturnType;
                            break;
                    }
                }

                position += size;
            }
        }

        private static int OperandSize(OperandType type, byte[] il, int position) => type switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, position),
            _ => 4,
        };

        private sealed class ForbiddenUsage
        {
            public static int Run()
            {
                using var client = new System.Net.Http.HttpClient();
                return client.DefaultRequestHeaders.Count();
            }
        }
    }
}
