// Isolated CLR 4 patch-generation probe. It never starts a campaign or invokes
// the native spawn method; Harmony must compile the production Prefix/transpiler.
using System;
using System.IO;
using System.Reflection;

internal static class Program
{
    private static string[] directories;

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string name = new AssemblyName(args.Name).Name + ".dll";
        foreach (string directory in directories)
        {
            string path = Path.Combine(directory, name);
            if (File.Exists(path)) return Assembly.LoadFrom(path);
        }
        return null;
    }

    private static int Main(string[] args)
    {
        if (args.Length != 3) return 2;
        directories = new[] { Path.GetDirectoryName(args[2]),
            Path.Combine(args[1], "bin", "Win64_Shipping_Client"),
            Path.GetDirectoryName(args[0]) };
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        try
        {
            Assembly harmony = Assembly.LoadFrom(args[2]);
            Assembly production = Assembly.LoadFrom(args[0]);
            Type patch = production.GetType("ModifiedArmy.Recruitment.Patches.ClanPartySpawnLimitTracePatch", true);
            Type harmonyType = harmony.GetType("HarmonyLib.Harmony", true);
            object owner = Activator.CreateInstance(harmonyType, new object[] { "ModifiedArmy.SpawnPatchRegression" });
            object processor = harmonyType.GetMethod("CreateClassProcessor").Invoke(owner, new object[] { patch });
            processor.GetType().GetMethod("Patch", Type.EmptyTypes).Invoke(processor, null);
            Console.WriteLine("PASS: production spawn Prefix/transpiler generated successfully on " +
                Environment.Version + " with " + harmony.Location);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL: " + exception);
            return 1;
        }
    }
}
