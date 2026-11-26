using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Gwosc
{
    /// <summary>
    /// An event's entry in the Gravitational Wave Open Science Center's catalogue, by its name (GW190521,
    /// GW250114_082203): the masses at the source, the redshift, the distance and which observatories have data,
    /// from gwosc.org's event API. Nothing else is sent but the name asked for. The entry holds no sky position and
    /// the strain here is not fetched, so such an event is drawn from the model, its wave arriving from overhead.
    /// </summary>
    public static class GwoscCatalog
    {
        public static IEnumerator Fetch(string name, Action<string> say, Action<MergerCustom> found)
        {
            name = Regex.Replace(name ?? "", "[^A-Za-z0-9_\\-]", "");
            if (name.Length == 0) { say("Type the name of an event. Example: GW190521."); yield break; }
            say($"Search for {name} in the GWOSC catalogue...");
            using var request = UnityWebRequest.Get($"https://gwosc.org/eventapi/json/event/{name}/");
            request.timeout = 20;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { say(request.responseCode == 404 ? $"GWOSC does not have an event with the name {name}." : $"GWOSC did not answer: {request.error}."); yield break; }
            var custom = Parse(request.downloadHandler.text, out string why);
            if (custom == null) { say(why); yield break; }
            say($"{custom.name}: {custom.m1:0.#} and {custom.m2:0.#} solar masses, distance {custom.mpc:0} Mpc, signal-to-noise ratio {custom.snr:0.#}. " + (custom.estimates.Count > 0 ? $"GWOSC gives {custom.estimates.Count} parameter estimate{(custom.estimates.Count == 1 ? "" : "s")}. " : "") + "The wave is a model.");
            found(custom);
        }

        /// <summary>The names of GWOSC's catalogues (GWTC-1-confident, GWTC-3-confident...), from its public API (null: GWOSC did not answer).</summary>
        public static IEnumerator Catalogues(Action<string> say, Action<List<string>> found)
        {
            say("Get the list of catalogues from GWOSC...");
            using var request = UnityWebRequest.Get("https://gwosc.org/eventapi/json/");
            request.timeout = 30;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { say($"GWOSC did not answer: {request.error}."); found(null); yield break; }
            var names = CatalogueNames(request.downloadHandler.text);
            say(names.Count > 0 ? $"GWOSC has {names.Count} catalogues. Select one." : "GWOSC gave no catalogues.");
            found(names);
        }

        /// <summary>The names of the events of one catalogue, in order.</summary>
        public static IEnumerator Events(string catalogue, Action<string> say, Action<List<string>> found)
        {
            say($"Get the events of {catalogue} from GWOSC...");
            using var request = UnityWebRequest.Get($"https://gwosc.org/eventapi/json/{Uri.EscapeDataString(catalogue)}/");
            request.timeout = 60;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { say($"GWOSC did not answer: {request.error}."); yield break; }
            var names = EventNames(request.downloadHandler.text);
            say($"{catalogue} has {names.Count} events. Select one.");
            found(names);
        }

        /// <summary>One event of the whole population: when, how far, how heavy, how clearly heard.</summary>
        public sealed class PopulationEvent
        {
            public string name, catalogue; public int version;
            public double gps, m1, m2, mpc, snr, chi;
            public double Total => m1 + m2;
        }

        // (The leap seconds GPS time is ahead of UTC by, from the GPS time they began: 16 from 2012-07-01, 17 from
        // 2015-07-01, 18 from 2017-01-01 and still.)
        static readonly (double from, int leap)[] leaps = { (1025136015, 16), (1119744016, 17), (1167264018, 18) };

        /// <summary>A GPS time as a UTC date and time (GPS counts from 1980-01-06 and has no leap seconds).</summary>
        public static DateTime Utc(double gps)
        {
            int leap = 15;
            foreach (var (from, l) in leaps) if (gps >= from) leap = l;
            return new DateTime(1980, 1, 6, 0, 0, 0, DateTimeKind.Utc).AddSeconds(gps - leap);
        }

        /// <summary>The observing runs, by GPS time: the sections of the population's circle.</summary>
        public static readonly (string name, double from, double to)[] Runs =
        {
            ("O1", 1126051217, 1137254417), ("O2", 1164556817, 1187733618), ("O3", 1238166018, 1269363618),
            ("O4a", 1368975618, 1389456018), ("O4b", 1396796418, 1422118818), ("O4c", 1422118818, 1447459218),
        };

        /// <summary>The run a GPS time falls in (-1: none of them).</summary>
        public static int RunOf(double gps)
        {
            for (int i = 0; i < Runs.Length; i++) if (gps >= Runs[i].from && gps < Runs[i].to) return i;
            return -1;
        }

        /// <summary>
        /// Every event GWOSC lists with its masses and its distance, once each (the entry of the latest catalogue
        /// and version; marginal candidates, auxiliary and outside lists left out), in order of time.
        /// </summary>
        public static List<PopulationEvent> PopulationOf(string json)
        {
            var best = new Dictionary<string, PopulationEvent>();
            var starts = Regex.Matches(json, "\"commonName\"");
            for (int i = 0; i < starts.Count; i++)
            {
                int from = starts[i].Index, to = i + 1 < starts.Count ? starts[i + 1].Index : json.Length;
                string part = json.Substring(from, to - from);
                string name = Text(part, "commonName"), catalogue = Text(part, "catalog.shortName");
                double? m1 = Number(part, "mass_1_source"), m2 = Number(part, "mass_2_source"), mpc = Number(part, "luminosity_distance"), gps = Number(part, "GPS");
                if (name == "" || m1 == null || m2 == null || mpc == null || gps == null) continue;
                if (Regex.IsMatch(catalogue, "marginal|IAS|Initial|Preliminary|auxiliary")) continue;
                var e = new PopulationEvent { name = name, catalogue = catalogue, version = (int)(Number(part, "version") ?? 1), gps = gps.Value, m1 = m1.Value, m2 = m2.Value, mpc = mpc.Value, snr = Number(part, "network_matched_filter_snr") ?? 0.0, chi = Number(part, "chi_eff") ?? 0.0 };
                if (!best.TryGetValue(name, out var have) || string.CompareOrdinal(e.catalogue, have.catalogue) > 0 || (e.catalogue == have.catalogue && e.version > have.version)) best[name] = e;
            }
            var list = new List<PopulationEvent>(best.Values);
            list.Sort((x, y) => x.gps.CompareTo(y.gps));
            return list;
        }

        static List<PopulationEvent> population;

        /// <summary>The whole population, from GWOSC's list of all events (asked for once a session).</summary>
        public static IEnumerator Population(Action<string> say, Action<List<PopulationEvent>> found)
        {
            if (population != null) { found(population); yield break; }
            say("Get every event from GWOSC...");
            using var request = UnityWebRequest.Get("https://gwosc.org/eventapi/json/allevents/");
            request.timeout = 60;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { say($"GWOSC did not answer: {request.error}."); yield break; }
            population = PopulationOf(request.downloadHandler.text);
            say($"GWOSC lists {population.Count} events with their masses and distance.");
            found(population);
        }

        public static List<string> CatalogueNames(string json)
        {
            var names = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*\\{\\s*\"description\"")) if (!names.Contains(m.Groups[1].Value)) names.Add(m.Groups[1].Value);
            return names;
        }

        public static List<string> EventNames(string json)
        {
            var names = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"commonName\"\\s*:\\s*\"([^\"]+)\"")) if (!names.Contains(m.Groups[1].Value)) names.Add(m.Groups[1].Value);
            names.Sort(string.CompareOrdinal);
            return names;
        }

        static double? Number(string text, string key)
        {
            var m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*(-?[0-9.]+(?:[eE][-+]?[0-9]+)?)");
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : (double?)null;
        }

        static string Text(string text, string key)
        {
            var m = Regex.Match(text, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : "";
        }

        /// <summary>
        /// The parameter estimates of an event's entry (its "parameters": one set a pipeline), those that give both
        /// masses: the preferred one first, then the other parameter estimations, then the searches.
        /// </summary>
        public static List<MergerEstimate> Estimates(string json)
        {
            var found = new List<MergerEstimate>();
            int at = json.IndexOf("\"parameters\"", StringComparison.Ordinal);
            int open = at < 0 ? -1 : json.IndexOf('{', at);
            if (open < 0) return found;
            // Each key of that object and the object it names, by counting braces (outside strings).
            int depth = 0, keyStart = 0, bodyStart = -1; bool inString = false; string key = "";
            for (int i = open; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    if (ch == '\\') i++;
                    else if (ch == '"') { inString = false; if (depth == 1 && bodyStart < 0) key = json.Substring(keyStart, i - keyStart); }
                    continue;
                }
                if (ch == '"') { inString = true; keyStart = i + 1; }
                else if (ch == '{') { depth++; if (depth == 2) bodyStart = i; }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 1 && bodyStart >= 0)
                    {
                        string body = json.Substring(bodyStart, i - bodyStart + 1);
                        bodyStart = -1;
                        double? m1 = Number(body, "mass_1_source"), m2 = Number(body, "mass_2_source");
                        if (m1 != null && m2 != null)
                            found.Add(new MergerEstimate
                            {
                                name = key, pipeline = Text(body, "pipeline_type"), waveform = Text(body, "waveform_family"),
                                preferred = Regex.IsMatch(body, "\"is_preferred\"\\s*:\\s*true"),
                                m1 = m1.Value, m2 = m2.Value, z = Number(body, "redshift") ?? 0.0, mpc = Number(body, "luminosity_distance") ?? 0.0, snr = Number(body, "network_matched_filter_snr") ?? 0.0,
                            });
                    }
                    if (depth <= 0) break;
                }
            }
            int Rank(MergerEstimate e) => e.preferred ? 0 : e.pipeline == "pe" ? 1 : 2;
            found.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : string.CompareOrdinal(a.name, b.name));
            return found;
        }

        /// <summary>The entry read from the API's answer (null, and why, when it lacks what is needed).</summary>
        public static MergerCustom Parse(string json, out string why)
        {
            why = "";
            double? Number(string key) => GwoscCatalog.Number(json, key);
            var common = Regex.Match(json, "\"commonName\"\\s*:\\s*\"([^\"]+)\"");
            double? m1 = Number("mass_1_source"), m2 = Number("mass_2_source"), mpc = Number("luminosity_distance");
            if (!common.Success || m1 == null || m2 == null || mpc == null) { why = "The GWOSC catalogue does not give the masses or the distance of this event."; return null; }
            var codes = new List<string>();
            foreach (Match m in Regex.Matches(json, "\"detector\"\\s*:\\s*\"([A-Z0-9]+)\"")) if (!codes.Contains(m.Groups[1].Value)) codes.Add(m.Groups[1].Value);
            // (The pair's effective spin stands for each body's: its size, for telling a spinning hole from a still one.)
            float spin = Mathf.Clamp01(Mathf.Abs((float)(Number("chi_eff") ?? 0.0)));
            return new MergerCustom { spin1 = spin, spin2 = spin, gps = Number("GPS") ?? 0.0, name = common.Groups[1].Value, m1 = m1.Value, m2 = m2.Value, z = Number("redshift") ?? 0.0, mpc = mpc.Value, snr = Number("network_matched_filter_snr") ?? 0.0, detectors = codes.ToArray(), estimates = Estimates(json) };
        }
    }
}
