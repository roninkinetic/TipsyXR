using System;
using System.Collections.Generic;
using System.Linq;

namespace TipsyXR.Presentation
{
    public enum PatronRole { Regular, Fishing, Story }

    public sealed class PatronProfile
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Species { get; }
        public PatronRole Role { get; }
        internal string Sheet { get; }
        internal int Columns { get; }

        internal PatronProfile(string id, string displayName, string species, PatronRole role,
            string sheet, int columns)
        {
            Id = id;
            DisplayName = displayName;
            Species = species.ToLowerInvariant();
            Role = role;
            Sheet = sheet;
            Columns = columns;
        }
    }

    public static class PatronCatalog
    {
        public const string SharkId = "shark";
        public const string ScottId = "scott";
        public const string AngleId = "angle";

        // Sheet names and cell counts follow the character scripts and NPC resources.
        static readonly PatronProfile[] profiles =
        {
            new PatronProfile(SharkId, "Shark", "Human", PatronRole.Story, "Loan-Sheet", 6),
            new PatronProfile("rebecca", "Rebecca", "Human", PatronRole.Regular, "Rebecca-Sheet", 6),
            new PatronProfile("sanji", "Sanji", "Human", PatronRole.Regular, "Sanji-Sheet", 8),
            new PatronProfile(ScottId, "Scott", "Human", PatronRole.Regular, "Scott-Sheet", 10),
            new PatronProfile("cesti", "Cesti", "Vampire", PatronRole.Regular, "Cesti-Sheet", 8),
            new PatronProfile("slime", "Slime", "Slime", PatronRole.Regular, "slime-Sheet", 6),
            new PatronProfile("tapioca", "Tapioca", "Slime", PatronRole.Regular, "slime_girl-Sheet", 6),
            new PatronProfile("gloop", "Gloop", "Slime", PatronRole.Regular, "slime-Sheet", 6),
            new PatronProfile("rapunzel", "Rapunzel", "Vampire", PatronRole.Regular, "Rapunzel-Sheet", 6),
            new PatronProfile("victoria", "Victoria", "Vampire", PatronRole.Regular, "Victoria-Sheet", 6),
            new PatronProfile("vampire", "Vampire", "Vampire", PatronRole.Regular, "vampire", 1),
            new PatronProfile(AngleId, "Angle", "Fish", PatronRole.Fishing, "Fishy-Sheet", 6),
            new PatronProfile("fishman", "Fishman", "Fish", PatronRole.Fishing, "Fishman-Sheet", 6)
        };

        public static IReadOnlyList<PatronProfile> Regular { get; } = ForRole(PatronRole.Regular);
        public static IReadOnlyList<PatronProfile> Fish { get; } = ForRole(PatronRole.Fishing);

        public static PatronProfile Get(string id) =>
            Array.Find(profiles, profile => string.Equals(profile.Id, id, StringComparison.OrdinalIgnoreCase));

        static IReadOnlyList<PatronProfile> ForRole(PatronRole role) =>
            Array.AsReadOnly(profiles.Where(profile => profile.Role == role).ToArray());
    }
}
