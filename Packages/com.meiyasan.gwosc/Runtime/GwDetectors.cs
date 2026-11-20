using System.Collections.Generic;
using UnityEngine;

namespace Gwosc
{
    /// <summary>A gravitational-wave observatory: where it is on the Earth.</summary>
    public readonly struct GwDetector
    {
        public readonly string Name, Code;
        public readonly float Latitude, Longitude;
        /// <summary>The way each arm points from the corner, in degrees from north toward east.</summary>
        public readonly float XArm, YArm;
        public GwDetector(string name, string code, float latitude, float longitude, float xArm = 0f, float yArm = 270f) { Name = name; Code = code; Latitude = latitude; Longitude = longitude; XArm = xArm; YArm = yArm; }

        /// <summary>North and east at the site, along the ground.</summary>
        public Vector3 North { get { float lat = Latitude * Mathf.Deg2Rad, lon = Longitude * Mathf.Deg2Rad; return new Vector3(-Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), -Mathf.Sin(lat) * Mathf.Sin(lon)); } }
        public Vector3 East { get { float lon = Longitude * Mathf.Deg2Rad; return new Vector3(-Mathf.Sin(lon), 0f, Mathf.Cos(lon)); } }
        /// <summary>The way an arm points, along the ground, for its bearing in degrees from north toward east.</summary>
        public Vector3 Along(float bearing) => North * Mathf.Cos(bearing * Mathf.Deg2Rad) + East * Mathf.Sin(bearing * Mathf.Deg2Rad);
        public Vector3 ArmX => Along(XArm);
        public Vector3 ArmY => Along(YArm);

        /// <summary>
        /// How much of a wave's plus polarisation the detector answers to (its antenna pattern, -1 to 1): the wave
        /// stretching space along <paramref name="across"/> and squeezing it along <paramref name="upward"/> (both
        /// across its line of travel). 1: its x arm lies along the stretch and its y arm along the squeeze; 0: the
        /// wave changes both arms alike, and the detector sees nothing; negative: the other way round.
        /// </summary>
        public float Response(Vector3 across, Vector3 upward)
        {
            Vector3 x = ArmX, y = ArmY;
            float xa = Vector3.Dot(x, across), xu = Vector3.Dot(x, upward), ya = Vector3.Dot(y, across), yu = Vector3.Dot(y, upward);
            return 0.5f * (xa * xa - xu * xu - ya * ya + yu * yu);
        }

        /// <summary>Its direction from the Earth's centre (y: north; x: longitude 0).</summary>
        public Vector3 Up
        {
            get
            {
                float lat = Latitude * Mathf.Deg2Rad, lon = Longitude * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
            }
        }
    }

    /// <summary>
    /// The observatories, and the geometry of a wave crossing the Earth at the speed of light: from the delays
    /// between detectors, a direction of travel that gives them; from a direction, when each detector is reached.
    /// </summary>
    public static class GwDetectors
    {
        public const float EarthKm = 6371f;
        public static readonly GwDetector Hanford = new("LIGO Hanford", "H1", 46.455f, -119.408f, 324.0f, 234.0f);
        public static readonly GwDetector Livingston = new("LIGO Livingston", "L1", 30.563f, -90.774f, 252.28f, 162.28f);
        public static readonly GwDetector Virgo = new("Virgo", "V1", 43.631f, 10.504f, 19.43f, 289.43f);
        public static readonly GwDetector Kagra = new("KAGRA", "K1", 36.412f, 137.306f, 60.40f, 330.40f);
        public static readonly GwDetector Geo600 = new("GEO600", "G1", 52.247f, 9.808f, 68.39f, 334.06f);
        /// <summary>Every observatory known here: LIGO Livingston and Hanford, Virgo near Pisa, KAGRA in Japan, GEO600 in Germany.</summary>
        public static readonly GwDetector[] All = { Livingston, Hanford, Virgo, Kagra, Geo600 };

        /// <summary>When a plane wave travelling along <paramref name="travel"/> reaches a detector, in seconds after it passes the Earth's centre.</summary>
        public static double Arrival(GwDetector detector, Vector3 travel) => EarthKm * (double)Vector3.Dot(detector.Up, travel) / GwBinary.LightKm;

        /// <summary>
        /// A direction of travel (unit) for which the detectors are reached with these delays after the first of them
        /// (seconds; two or three detectors). Two detectors leave a ring of directions and three a pair: the one
        /// heading north is taken (a source in the southern sky, as GW150914 and GW170817 were).
        /// </summary>
        public static Vector3 Travel(IList<GwDetector> detectors, IList<double> delays)
        {
            Vector3 north = Vector3.up;
            Vector3 d1 = (detectors[1].Up - detectors[0].Up) * EarthKm;
            float a = (float)(GwBinary.LightKm * (delays[1] - delays[0]));
            if (detectors.Count < 3)
            {
                Vector3 along = d1.normalized;
                float part = Mathf.Clamp(a / d1.magnitude, -1f, 1f);
                Vector3 across = (north - Vector3.Dot(north, along) * along).normalized;
                return (part * along + Mathf.Sqrt(1f - part * part) * across).normalized;
            }
            Vector3 d2 = (detectors[2].Up - detectors[0].Up) * EarthKm;
            float b = (float)(GwBinary.LightKm * (delays[2] - delays[0]));
            float g11 = Vector3.Dot(d1, d1), g12 = Vector3.Dot(d1, d2), g22 = Vector3.Dot(d2, d2), det = g11 * g22 - g12 * g12;
            Vector3 inPlane = (a * g22 - b * g12) / det * d1 + (b * g11 - a * g12) / det * d2;
            Vector3 out3 = Vector3.Cross(d1, d2).normalized;
            if (Vector3.Dot(out3, north) < 0f) out3 = -out3;
            return (inPlane + Mathf.Sqrt(Mathf.Max(0f, 1f - inPlane.sqrMagnitude)) * out3).normalized;
        }
    }
}
