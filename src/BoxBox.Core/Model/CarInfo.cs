using System;
using System.Linq;

namespace BoxBox.Core.Model
{
    /// <summary>Helpers that turn the sim's car and tyre names into short display text.</summary>
    public static class CarInfo
    {
        // Longest names first so "Aston Martin" wins over a shorter match.
        private static readonly (string Prefix, string Make)[] Makes =
        {
            ("Aston Martin", "Aston Martin"),
            ("Alfa Romeo", "Alfa Romeo"),
            ("Mercedes-AMG", "Mercedes"),
            ("Mercedes", "Mercedes"),
            ("Lamborghini", "Lamborghini"),
            ("Alpine", "Alpine"),
            ("Acura", "Acura"),
            ("Audi", "Audi"),
            ("BMW", "BMW"),
            ("Cadillac", "Cadillac"),
            ("Chevrolet", "Chevrolet"),
            ("Corvette", "Chevrolet"),
            ("Dallara", "Dallara"),
            ("Ferrari", "Ferrari"),
            ("Ford", "Ford"),
            ("Genesis", "Genesis"),
            ("Ginetta", "Ginetta"),
            ("Glickenhaus", "Glickenhaus"),
            ("Honda", "Honda"),
            ("Hyundai", "Hyundai"),
            ("Isotta", "Isotta Fraschini"),
            ("Lexus", "Lexus"),
            ("Ligier", "Ligier"),
            ("Lotus", "Lotus"),
            ("Mazda", "Mazda"),
            ("McLaren", "McLaren"),
            ("Nissan", "Nissan"),
            ("Oreca", "Oreca"),
            ("Peugeot", "Peugeot"),
            ("Porsche", "Porsche"),
            ("Renault", "Renault"),
            ("Subaru", "Subaru"),
            ("Toyota", "Toyota"),
            ("Vanwall", "Vanwall"),
            ("Volkswagen", "Volkswagen"),
            ("VW", "Volkswagen"),
        };

        /// <summary>Manufacturer from a car name; the first word when the make is not in the list.</summary>
        public static string Make(string? carName)
        {
            if (string.IsNullOrWhiteSpace(carName)) return "";
            var name = carName!.Trim();
            foreach (var (prefix, make) in Makes)
            {
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return make;
            }

            // Some sims put the team or year first ("2023 Porsche 963"); look for a known make anywhere.
            foreach (var (prefix, make) in Makes)
            {
                if (name.IndexOf(" " + prefix, StringComparison.OrdinalIgnoreCase) >= 0) return make;
            }

            return name.Split(' ').First();
        }

        /// <summary>Dry or wet from a compound name.</summary>
        public static TyreType TyreTypeOf(string? compound)
        {
            if (string.IsNullOrWhiteSpace(compound)) return TyreType.Unknown;
            var c = compound!.Trim().ToLowerInvariant();
            if (c.Contains("wet") || c.Contains("rain") || c.Contains("inter") || c == "w") return TyreType.Wet;
            return TyreType.Dry;
        }

        /// <summary>One letter for the tyre badge: D for dry, W for wet, empty when unknown.</summary>
        public static string TyreLetter(string? compound)
        {
            switch (TyreTypeOf(compound))
            {
                case TyreType.Dry: return "D";
                case TyreType.Wet: return "W";
                default: return "";
            }
        }
    }
}
