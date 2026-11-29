using Jotunn.Entities;

namespace NhxMagicWeapons.Bosses
{
    // A cheat for the twins (needs devcommands; an admin's on a server):
    //   nhx_boss damage        the share of their damage the twins deal in this world
    //   nhx_boss damage <%>    sets it, for the whole world and every player in it, kept with the world (BossDamage; 100
    //                          as built)
    // Its testing subcommands (level, health, drain) went on the user's word, 2026-11-30 ("keep nhx_boss damage, remove
    // the rest"), as its summon, follow and stay had on 2026-11-17: the fight is tested at an altar
    internal class BossCommand : ConsoleCommand
    {
        public override string Name => "nhx_boss";
        public override string Help => "damage [<%>] - the share of their damage the twin bosses deal, for the whole world";
        public override bool IsCheat => true;

        public override void Run(string[] args, Terminal context)
        {
            if (!Player.m_localPlayer)
            {
                return;
            }
            if (args.Length > 0 && args[0].ToLowerInvariant() != "damage")
            {
                context?.AddString($"Unknown: {args[0]}. Usage: {Name} {Help}");
                return;
            }
            Damage(args, context);
        }

        // nhx_boss damage [<%>]: the world's share of the twins' damage, wherever they are. The server keeps it and sends
        // it to every game, this one too (so it reads as set a moment later)
        private void Damage(string[] args, Terminal context)
        {
            float now = BossDamage.Percent;
            if (args.Length < 2)
            {
                context?.AddString($"The twins deal {now:0.##}% of their damage in this world. {Name} damage <percent> to change it, {BossDamage.MinPercent:0} to {BossDamage.MaxPercent:0} (100: as built).");
                return;
            }
            string text = args[1].TrimEnd('%');
            if (!float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float percent)
                || percent < BossDamage.MinPercent || percent > BossDamage.MaxPercent)
            {
                context?.AddString($"Usage: {Name} damage <percent>, {BossDamage.MinPercent:0} to {BossDamage.MaxPercent:0} (100: as built).");
                return;
            }
            BossDamage.Set(percent);
            context?.AddString($"The twins now deal {percent:0.##}% of their damage in this world, for every player (was {now:0.##}%). Kept with the world.");
        }
    }
}
