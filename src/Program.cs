using System;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

namespace Gorky17Trainer
{
    internal static class Program
    {
        // Command line (for scripting and testing):
        //   --game <folder>              game folder (otherwise auto-detected)
        //   --opengorky <exe>            also change this OpenGorky.exe from now on; "none" stops that
        //   --health <n> / --damage <n>  change enemy health / damage by n percent
        //   --stat <ally.hro> <stat> <n> set an ally statistic
        //   --item <ally.hro> <item.s> <n>  set a starting item quantity
        //   --short-stun                 enemies lose one turn to a stun instead of two
        //   --short-freeze               the same for freezing
        //   --randomize <seed>           random immunities and armor (the same seed gives the same result)
        //   --randomize-loot <seed>      random weapons and ammunition in the chests
        //   --boost-healing              random loot has about a third more healing
        //   --scarce-ammo                random loot has less ammunition
        //   --randomize-monsters <seed>  random monsters and reinforcements in the battles
        //   --boss-reinforcements        random battles include reinforcements for boss and soldier fights
        //   --monster-strength <n>       how strong random monsters are, 0 to 100 (30 = like the original ones, the default)
        //   --reinforcements <n>         how many and how strong new reinforcements are, 0 to 100 (normally 30)
        //   --new-run <seed>             all three, like the New run button with its default options
        //   --profile <file>             apply a saved profile (later options adjust it)
        //   --restore                    put the original files back
        // The change options replace whatever was applied before.
        [STAThread]
        private static int Main(string[] args)
        {
            string game = null, openGorky = null;
            var profile = new Profile();
            bool restore = false, bosses = false, healing = false, scarce = false;
            int strength = new BattleRandomizer().Strength, arrivals = new BattleRandomizer().Arrivals;
            int? seed = null, lootSeed = null, monsterSeed = null;
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--game") game = args[++i];
                    else if (args[i] == "--opengorky") openGorky = args[++i];
                    else if (args[i] == "--health") profile.HealthPercent = Number(args[++i]);
                    else if (args[i] == "--damage") profile.DamagePercent = Number(args[++i]);
                    else if (args[i] == "--stat") profile.Stats[Profile.Key(args[++i], args[++i])] = Number(args[++i]);
                    else if (args[i] == "--item") profile.Items[Profile.Key(args[++i], args[++i])] = Number(args[++i]);
                    else if (args[i] == "--short-stun") profile.ShortStun = true;
                    else if (args[i] == "--short-freeze") profile.ShortFreeze = true;
                    else if (args[i] == "--randomize") seed = Number(args[++i]);
                    else if (args[i] == "--randomize-loot") lootSeed = Number(args[++i]);
                    else if (args[i] == "--boss-reinforcements") bosses = true;
                    else if (args[i] == "--boost-healing") healing = true;
                    else if (args[i] == "--scarce-ammo") scarce = true;
                    else if (args[i] == "--monster-strength") strength = Level(args[++i]);
                    else if (args[i] == "--reinforcements") arrivals = Level(args[++i]);
                    else if (args[i] == "--randomize-monsters") monsterSeed = Number(args[++i]);
                    else if (args[i] == "--new-run")
                    {
                        seed = lootSeed = monsterSeed = profile.Seed = Number(args[++i]);
                        bosses = Difficulty.All[Difficulty.Usual].Bosses;
                    }
                    else if (args[i] == "--profile") profile = Profile.Load(args[++i]);
                    else if (args[i] == "--restore") restore = true;
                    else throw new ArgumentException("Unknown option: " + args[i]);
                }
                if (game == null) game = GameFolders.Find().Find(f => true);

                if (openGorky != null)
                {
                    if (!Patcher.IsGameDir(game)) throw new DirectoryNotFoundException("Gorky 17 folder not found.");
                    new Patcher(game).SetOpenGorky(openGorky == "none" ? null : Path.GetFullPath(openGorky));
                    if (!restore && seed == null && lootSeed == null && monsterSeed == null && profile.IsOriginal) return 0;
                }
                if (restore || seed != null || lootSeed != null || monsterSeed != null || !profile.IsOriginal)
                {
                    if (!Patcher.IsGameDir(game)) throw new DirectoryNotFoundException("Gorky 17 folder not found.");
                    var patcher = new Patcher(game);
                    if (restore) patcher.Restore();
                    else
                    {
                        if (seed != null) new ImmunityRandomizer().Run(patcher.LoadData(), profile, new Random(seed.Value));
                        if (monsterSeed != null)
                            new BattleRandomizer { Bosses = bosses, Strength = strength, Arrivals = arrivals }
                                .Run(patcher.LoadData(), profile, new Random(monsterSeed.Value));
                        if (lootSeed != null)     // after the monsters: it has bullets for all of them
                            new LootRandomizer { Healing = healing, ScarceAmmo = scarce }.Run(patcher.LoadData(), profile, new Random(lootSeed.Value));
                        patcher.Apply(profile);
                        if (patcher.OpenGorkyNote() != "") Console.WriteLine(patcher.OpenGorkyNote());
                    }
                    return 0;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }

            new Thread(Prepare) { IsBackground = true }.Start();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Start();
            Zoom.Start();
            Application.Run(new MainForm(game));
            return 0;
        }

        // Windows translates a .NET program while it runs. Another processor core can do that ahead, while the window is being made.
        private static void Prepare()
        {
            foreach (Type type in typeof(Program).Assembly.GetTypes())
                foreach (MethodBase method in type.GetMembers(BindingFlags.DeclaredOnly | BindingFlags.Static | BindingFlags.Instance
                    | BindingFlags.Public | BindingFlags.NonPublic).OfType<MethodBase>())
                {
                    if (method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                    try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
                    catch (Exception) { }       // then it is done when it is needed
                }
        }

        private static int Number(string s)
        {
            return int.Parse(s, CultureInfo.InvariantCulture);
        }

        private static int Level(string s)
        {
            int n = Number(s);
            if (n < 0 || n > 100) throw new ArgumentException("Between 0 and 100, please: " + s);
            return n;
        }
    }
}
