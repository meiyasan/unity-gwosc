using System;
using UnityEngine;

namespace Gwosc
{
    /// <summary>What a body is: one of the four kinds of black hole, or a star.</summary>
    public enum BodyKind { Schwarzschild, Kerr, ReissnerNordstrom, KerrNewman, NeutronStar, WhiteDwarf, RedDwarf, SunLike, BlueStar }

    /// <summary>
    /// What a body is, told from its numbers: its mass, its radius when it is known, its spin and its charge. A
    /// black hole is one of four kinds by whether it spins and whether it is charged (Schwarzschild: neither;
    /// Kerr: spin; Reissner-Nordstrom: charge; Kerr-Newman: both). A body with a surface is told by how compact it
    /// is (its horizon's radius over its own): a neutron star, a white dwarf, or a star that burns, red, sun-like
    /// or blue by its mass. With no radius given the body is one heard by its gravitational waves, and so compact:
    /// a neutron star under <see cref="StarLimit"/> suns, a black hole over it. Each kind has the radius its mass
    /// gives it and a colour to be drawn in.
    /// </summary>
    public static class MergerBody
    {
        /// <summary>Under this many suns a compact body is a neutron star, over it a black hole.</summary>
        public const double StarLimit = 2.5;
        /// <summary>A white dwarf can be no heavier (Chandrasekhar's limit), in suns.</summary>
        public const double DwarfLimit = 1.44;
        /// <summary>A spin or a charge under this much, of the most there can be, counts as none.</summary>
        public const double None = 0.05;
        const double SunKm = 1.476625, SunRadiusKm = 695700.0;

        public static bool IsBlackHole(BodyKind kind) => kind <= BodyKind.KerrNewman;

        /// <summary>The kind of black hole a spin and a charge make (each 0 to 1, of the most there can be).</summary>
        public static BodyKind HoleKind(double spin, double charge) =>
            Math.Abs(spin) < None ? (Math.Abs(charge) < None ? BodyKind.Schwarzschild : BodyKind.ReissnerNordstrom) : (Math.Abs(charge) < None ? BodyKind.Kerr : BodyKind.KerrNewman);

        /// <summary>
        /// What a body of so many suns is. <paramref name="radiusKm"/> 0: not known (a body heard by its waves).
        /// </summary>
        public static BodyKind Deduce(double suns, double radiusKm = 0.0, double spin = 0.0, double charge = 0.0)
        {
            if (radiusKm <= 0.0) return suns < StarLimit ? BodyKind.NeutronStar : HoleKind(spin, charge);
            double horizon = HorizonKm(suns, spin, charge), compact = horizon / radiusKm;
            if (compact >= 0.95) return HoleKind(spin, charge);
            if (compact > 0.05) return BodyKind.NeutronStar;        // (a neutron star's is about a third)
            if (compact > 2e-5 && suns <= DwarfLimit) return BodyKind.WhiteDwarf;   // (about 4e-4; the sun's is 4e-6)
            return suns < 0.6 ? BodyKind.RedDwarf : suns < 1.5 ? BodyKind.SunLike : BodyKind.BlueStar;
        }

        /// <summary>A black hole's horizon, in km: M + sqrt(M^2 - a^2 - Q^2), spin and charge of the most there can be together (a^2 + Q^2 at most 1).</summary>
        public static double HorizonKm(double suns, double spin = 0.0, double charge = 0.0)
        {
            double left = Math.Max(0.0, 1.0 - spin * spin - charge * charge);
            return SunKm * suns * (1.0 + Math.Sqrt(left));
        }

        /// <summary>The radius a body of a kind and a mass has, in km: a hole's horizon; 12 km for a neutron star;
        /// a white dwarf smaller as it is heavier (8,770 km at one sun); a burning star as mass^0.8 of the sun's.</summary>
        public static double RadiusKm(BodyKind kind, double suns, double spin = 0.0, double charge = 0.0) => kind switch
        {
            BodyKind.NeutronStar => 12.0,
            BodyKind.WhiteDwarf => 8770.0 * Math.Pow(Math.Max(0.05, suns), -1.0 / 3.0),
            BodyKind.RedDwarf or BodyKind.SunLike or BodyKind.BlueStar => SunRadiusKm * Math.Pow(Math.Max(0.05, suns), 0.8),
            _ => HorizonKm(suns, spin, charge),
        };

        public static string Name(BodyKind kind) => kind switch
        {
            BodyKind.Schwarzschild => "Black hole (Schwarzschild)",
            BodyKind.Kerr => "Spinning black hole (Kerr)",
            BodyKind.ReissnerNordstrom => "Charged black hole (Reissner-Nordstrom)",
            BodyKind.KerrNewman => "Spinning, charged black hole (Kerr-Newman)",
            BodyKind.NeutronStar => "Neutron star",
            BodyKind.WhiteDwarf => "White dwarf",
            BodyKind.RedDwarf => "Red dwarf",
            BodyKind.SunLike => "Sun-like star",
            _ => "Blue star",
        };

        /// <summary>How a kind is drawn: its body's colour, and its rim's (a hole is black, told by its rim).</summary>
        public static (Color core, Color rim) Colours(BodyKind kind) => kind switch
        {
            BodyKind.Schwarzschild => (Color.black, new Color(0.55f, 0.75f, 1f)),
            BodyKind.Kerr => (Color.black, new Color(1f, 0.78f, 0.4f)),
            BodyKind.ReissnerNordstrom => (Color.black, new Color(0.8f, 0.55f, 1f)),
            BodyKind.KerrNewman => (Color.black, new Color(0.5f, 1f, 0.7f)),
            BodyKind.NeutronStar => (new Color(0.72f, 0.86f, 1f), Color.white),
            BodyKind.WhiteDwarf => (new Color(0.95f, 0.96f, 1f), Color.white),
            BodyKind.RedDwarf => (new Color(1f, 0.42f, 0.25f), new Color(1f, 0.7f, 0.5f)),
            BodyKind.SunLike => (new Color(1f, 0.86f, 0.45f), new Color(1f, 0.97f, 0.8f)),
            _ => (new Color(0.55f, 0.7f, 1f), new Color(0.85f, 0.92f, 1f)),
        };
    }
}
