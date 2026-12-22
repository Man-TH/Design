using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace Design.Essais
{
    // Lit l'IL du programme : textes écrits en dur et membres WinRT appelés.
    public static partial class Lanceur
    {
        static readonly Dictionary<short, OpCode> codesIL = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (OpCode)f.GetValue(null)).ToDictionary(o => o.Value);

        // Instructions à jeton (méthode, champ, type, texte) de chaque méthode : (méthode, opcode, jeton).
        static IEnumerable<Tuple<MethodBase, OpCode, int>> InstructionsDuProgramme()
        {
            const BindingFlags tout = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            foreach (var t in typeof(Programme).Assembly.GetTypes())
            {
                if (t.Namespace == null || t.Namespace.StartsWith("Design.Essais")) continue;
                foreach (var m in t.GetMethods(tout).Cast<MethodBase>().Concat(t.GetConstructors(tout)))
                {
                    MethodBody b; try { b = m.GetMethodBody(); } catch (Exception) { continue; }
                    if (b == null) continue;
                    var il = b.GetILAsByteArray();
                    for (int i = 0; i < il.Length;)
                    {
                        OpCode op; short v = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
                        if (!codesIL.TryGetValue(v, out op)) throw new InvalidOperationException("instruction inconnue " + v.ToString("X") + " dans " + t.FullName + "." + m.Name);
                        i += op.Size;
                        int n;
                        switch (op.OperandType)
                        {
                            case OperandType.InlineNone: n = 0; break;
                            case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: n = 1; break;
                            case OperandType.InlineVar: n = 2; break;
                            case OperandType.InlineI8: case OperandType.InlineR: n = 8; break;
                            case OperandType.InlineSwitch: n = 4 + 4 * BitConverter.ToInt32(il, i); break;
                            default: n = 4; break;
                        }
                        if (op.OperandType == OperandType.InlineMethod || op.OperandType == OperandType.InlineField || op.OperandType == OperandType.InlineType
                            || op.OperandType == OperandType.InlineTok || op.OperandType == OperandType.InlineString)
                            yield return Tuple.Create(m, op, BitConverter.ToInt32(il, i));
                        i += n;
                    }
                }
            }
        }

        // Icônes (zone à usage privé) écrites dans les textes du programme.
        static SortedSet<int> IconesDuProgramme()
        {
            var r = new SortedSet<int>();
            foreach (var x in InstructionsDuProgramme())
            {
                if (x.Item2.OperandType != OperandType.InlineString) continue;
                foreach (char c in x.Item1.Module.ResolveString(x.Item3)) if (c >= '\uE000' && c <= '\uF8FF') r.Add(c);
            }
            return r;
        }

        // Plus haute version de chaque contrat d'API demandée par les membres WinRT appelés, en comptant leur
        // type et l'interface qui les porte.
        static Dictionary<string, int> ContratsWinRT(Func<MethodBase, bool> retenir, out string erreurs, out Dictionary<string, string> origines)
        {
            ResolveEventHandler resoudre = (s, e) =>
            {
                string ns = e.Name.Substring(0, Math.Max(0, e.Name.LastIndexOf('.')));
                foreach (var essai in new[] { ns, "Windows.Foundation" })
                {
                    var ty = Type.GetType(e.Name + ", " + essai + ", ContentType=WindowsRuntime");
                    if (ty != null) return ty.Assembly;
                }
                return null;
            };
            AppDomain.CurrentDomain.TypeResolve += resoudre;
            var max = new Dictionary<string, int>();
            var ou = new Dictionary<string, string>();
            string membre = null;
            var echecs = new SortedSet<string>();
            Action<IEnumerable<CustomAttributeData>> noter = a => { foreach (var d in a) NoterContrat(d, max, ou, membre); };
            try
            {
                foreach (var x in InstructionsDuProgramme())
                {
                    if (x.Item2.OperandType == OperandType.InlineString) continue;
                    var m = x.Item1;
                    if (!retenir(m)) continue;
                    MemberInfo mb;
                    try
                    {
                        mb = m.Module.ResolveMember(x.Item3, m.DeclaringType.IsGenericType ? m.DeclaringType.GetGenericArguments() : null,
                            m.IsGenericMethod ? m.GetGenericArguments() : null);
                    }
                    catch (Exception e) { echecs.Add(m.DeclaringType.FullName + "." + m.Name + " : " + e.GetType().Name); continue; }
                    var dt = mb is Type ? (Type)mb : mb.DeclaringType;
                    if (dt != null && dt.IsGenericType) dt = dt.GetGenericTypeDefinition();
                    if (dt == null || (dt.Attributes & TypeAttributes.WindowsRuntime) == 0) continue;
                    membre = dt.FullName + (mb is Type ? "" : "." + mb.Name);
                    try
                    {
                        noter(mb.GetCustomAttributesData());
                        noter(dt.GetCustomAttributesData());
                        var mi = mb as MethodInfo;
                        if (mi == null) continue;
                        if (mi.IsStatic)
                        {
                            foreach (var d in dt.GetCustomAttributesData())
                            {
                                if (d.AttributeType.Name != "StaticAttribute" || d.ConstructorArguments.Count < 3) continue;
                                var itf = d.ConstructorArguments[0].Value as Type;
                                if (itf != null && itf.GetMethods().Any(y => y.Name == mi.Name && MemesParametres(y, mi)))
                                    NoterVersion(d.ConstructorArguments[2].Value, d.ConstructorArguments[1].Value, max, ou, membre);
                            }
                        }
                        else if (!dt.IsInterface)
                        {
                            foreach (var itf in dt.GetInterfaces())
                            {
                                var carte = dt.GetInterfaceMap(itf);
                                if (Array.IndexOf(carte.TargetMethods, mi) >= 0) noter(itf.GetCustomAttributesData());
                            }
                        }
                    }
                    catch (Exception e) { echecs.Add(dt.FullName + "." + mb.Name + " : " + e.GetType().Name); }
                }
            }
            finally { AppDomain.CurrentDomain.TypeResolve -= resoudre; }
            erreurs = string.Join(" ; ", echecs);
            origines = ou;
            return max;
        }

        // Une interface statique plus récente peut ajouter une surcharge du même nom : on compare les
        // paramètres.
        static bool MemesParametres(MethodInfo a, MethodInfo b)
        {
            var pa = a.GetParameters(); var pb = b.GetParameters();
            if (pa.Length != pb.Length) return false;
            for (int i = 0; i < pa.Length; i++) if (pa[i].ParameterType.FullName != pb[i].ParameterType.FullName) return false;
            return true;
        }

        static void NoterContrat(CustomAttributeData d, Dictionary<string, int> max, Dictionary<string, string> ou, string membre)
        {
            if (d.AttributeType.FullName != "Windows.Foundation.Metadata.ContractVersionAttribute" || d.ConstructorArguments.Count != 2) return;
            NoterVersion(d.ConstructorArguments[0].Value, d.ConstructorArguments[1].Value, max, ou, membre);
        }

        // Contrat désigné par son type ou son nom. La version tient sur 32 bits, la majeure dans les 16 de
        // poids fort.
        static void NoterVersion(object contrat, object version, Dictionary<string, int> max, Dictionary<string, string> ou, string membre)
        {
            string nom = contrat is Type ? ((Type)contrat).Name : Convert.ToString(contrat);
            nom = nom.Substring(nom.LastIndexOf('.') + 1);
            int v = (int)(Convert.ToUInt32(version) >> 16), deja;
            if (!max.TryGetValue(nom, out deja) || v > deja) { max[nom] = v; ou[nom] = membre; }
        }
    }
}
