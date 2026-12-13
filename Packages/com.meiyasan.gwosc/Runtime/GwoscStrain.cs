using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Gwosc
{
    /// <summary>
    /// The strain an observatory recorded around an event, from the Gravitational Wave Open Science Center: the 32 s
    /// at 4 kHz GWOSC publishes for each detector of an event (its cleaned release, as GWOSC gives it), whitened and
    /// band-passed as GWOSC's tutorials do it, with the model fitted to it through the same filter.
    ///
    /// Where the files are: GWOSC's API (api/v2) lists an event's versions and each version's strain files; the latest
    /// version of an event may list only the 4096 s files (over 100 MB), so the versions are looked through from the
    /// latest down for the short ones. Nothing is sent but the event's name. Each file is kept in the cache once
    /// downloaded, so an event is fetched once.
    /// </summary>
    public static class GwoscStrain
    {
        /// <summary>What is kept of a detector's recording: its whitened, band-passed strain against the event's time
        /// (seconds from the peak at the Earth's centre, as the scene counts it), and the model fitted to it, both of
        /// the fitted model's peak (1).</summary>
        public sealed class Cleaned
        {
            public string code;
            /// <summary>Time of each sample, in the scene's seconds; the data are shifted so the model's peak and the
            /// recording's agree (<see cref="shift"/>).</summary>
            public float[] x, y, model;
            /// <summary>Samples a second.</summary>
            public int rate;
            /// <summary>The band kept, hertz.</summary>
            public float low, high;
            /// <summary>How far the recording was moved to meet the model, seconds (the catalogue's time is to a tenth of
            /// a second, and the model's arrival at each detector an estimate).</summary>
            public double shift;
            /// <summary>The fitted model's peak over the noise's spread (a rough signal to noise, per sample): under
            /// <see cref="Faint"/>, the chirp is not seen in the strain itself, and the recording is left at its own time.</summary>
            public float clarity;
            /// <summary>Whether the model stands out of the noise (<see cref="clarity"/> at least <see cref="Faint"/>).</summary>
            public bool Clear => clarity >= Faint;
            /// <summary>The file it came from.</summary>
            public string file;
        }

        /// <summary>The fitted model's peak, of the noise's spread, under which the chirp is not seen in the strain.</summary>
        public const float Faint = 2f;

        static string CacheFolder => Path.Combine(Application.temporaryCachePath, "GWOSC strain");

        // ---- where the files are ----------------------------------------------------------------------------------

        /// <summary>
        /// The 32 s, 4 kHz text files of an event for each detector asked for (code to URL; those GWOSC has none of
        /// are left out), from the latest version that has them. found(null): GWOSC did not answer.
        /// </summary>
        public static IEnumerator Locate(string name, IList<string> codes, Action<string> say, Action<Dictionary<string, string>> found)
        {
            name = Regex.Replace(name ?? "", "[^A-Za-z0-9_\\-]", "");
            var urls = new Dictionary<string, string>();
            if (name.Length == 0) { found(urls); yield break; }
            say?.Invoke($"Look for {name}'s strain files at GWOSC...");
            using (var request = UnityWebRequest.Get($"https://gwosc.org/api/v2/events/{name}"))
            {
                request.timeout = 20;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) { found(request.responseCode == 404 ? urls : null); yield break; }
                var versions = Versions(request.downloadHandler.text);
                for (int v = versions.Count - 1; v >= 0 && urls.Count < codes.Count; v--)
                {
                    string page = versions[v];
                    int pages = 0;
                    while (!string.IsNullOrEmpty(page) && pages++ < 6)
                    {
                        using var list = UnityWebRequest.Get(page);
                        list.timeout = 20;
                        yield return list.SendWebRequest();
                        if (list.result != UnityWebRequest.Result.Success) break;
                        string json = list.downloadHandler.text;
                        foreach (string code in codes)
                            if (!urls.ContainsKey(code) && ShortFile(json, code) is { } url) urls[code] = url;
                        page = Next(json);
                    }
                }
            }
            found(urls);
        }

        /// <summary>The strain-file lists of an event's versions, oldest first (from api/v2/events/NAME).</summary>
        public static List<string> Versions(string json)
        {
            var list = new List<(int v, string url)>();
            foreach (Match m in Regex.Matches(json, "\"version\"\\s*:\\s*(\\d+)[^}]*?\"detail_url\"\\s*:\\s*\"([^\"]+)\""))
                list.Add((int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value.TrimEnd('/') + "/strain-files"));
            list.Sort((a, b) => a.v.CompareTo(b.v));
            return list.ConvertAll(e => e.url);
        }

        /// <summary>The 32 s, 4 kHz text file of a detector in a page of strain files; null if the page has none.</summary>
        public static string ShortFile(string json, string code)
        {
            foreach (Match m in Regex.Matches(json, "\\{[^{}]*\\}"))
            {
                string one = m.Value;
                if (!Regex.IsMatch(one, $"\"detector\"\\s*:\\s*\"{Regex.Escape(code)}\"")) continue;
                if (!Regex.IsMatch(one, "\"sample_rate_kHz\"\\s*:\\s*4\\b") || !Regex.IsMatch(one, "\"duration\"\\s*:\\s*32\\b")) continue;
                if (!Regex.IsMatch(one, "\"file_format\"\\s*:\\s*\"TXT\"")) continue;
                var url = Regex.Match(one, "\"download_url\"\\s*:\\s*\"([^\"]+)\"");
                if (url.Success) return url.Groups[1].Value;
            }
            return null;
        }

        static string Next(string json)
        {
            var m = Regex.Match(json, "\"next\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        // ---- the file ---------------------------------------------------------------------------------------------

        /// <summary>A file's bytes: from the cache, or downloaded into it. found(null): it could not be had.</summary>
        public static IEnumerator Download(string url, Action<string> say, Action<byte[]> found)
        {
            string file = Path.GetFileName(new Uri(url).AbsolutePath), path = Path.Combine(CacheFolder, file);
            if (File.Exists(path))
            {
                byte[] kept = null;
                try { kept = File.ReadAllBytes(path); } catch (IOException) { }
                if (kept != null && kept.Length > 0) { found(kept); yield break; }
            }
            say?.Invoke($"Download {file} from GWOSC...");
            using var request = UnityWebRequest.Get(url);
            request.timeout = 120;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { found(null); yield break; }
            byte[] data = request.downloadHandler.data;
            try { Directory.CreateDirectory(CacheFolder); File.WriteAllBytes(path, data); } catch (IOException) { }
            found(data);
        }

        /// <summary>A GWOSC text file of strain (gzipped, one sample a line after its # lines), and the GPS time of its
        /// first sample from its name (H-H1_GWOSC_4KHZ_R1-1126259447-32.txt.gz).</summary>
        public static float[] Read(byte[] gz, string file, out double start, out int rate)
        {
            start = 0; rate = 0;
            var name = Regex.Match(file ?? "", "-(\\d+)-(\\d+)\\.txt");
            double duration = name.Success ? double.Parse(name.Groups[2].Value, CultureInfo.InvariantCulture) : 32.0;
            if (name.Success) start = double.Parse(name.Groups[1].Value, CultureInfo.InvariantCulture);
            var samples = new List<float>(140000);
            using (var stream = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (double.TryParse(line, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) samples.Add((float)v);
                }
            }
            rate = Mathf.RoundToInt((float)(samples.Count / duration));
            return samples.ToArray();
        }

        // ---- whitened and band-passed -----------------------------------------------------------------------------

        /// <summary>
        /// A recording whitened (each frequency divided by the noise's spread there, from Welch's average of 4 s Hann
        /// windows) and band-passed (low to high hertz, eased at both ends), then the model through the same filter,
        /// moved in time (within <paramref name="search"/> seconds) to where it meets the recording best, and fitted
        /// to it with its quadrature (an amplitude and a phase). <paramref name="model"/> and <paramref name="quadrature"/>:
        /// the model's two polarisations against the time from the peak at this detector; <paramref name="arrival"/>:
        /// when the peak reaches it, in the scene's seconds; <paramref name="gps"/>: the scene's 0. The result from
        /// <paramref name="keepFrom"/> to <paramref name="keepTo"/> (scene seconds, within the file less a second at each end).
        /// </summary>
        public static Cleaned Clean(string code, string file, float[] raw, double start, int rate, double gps, double arrival,
            Func<double, double> model, Func<double, double> quadrature, double modelFrom, float low, float high,
            double fitFrom, double fitTo, double search, double keepFrom, double keepTo)
        {
            int n = raw.Length, size = 1; while (size < n) size <<= 1;
            // The noise's spread at each frequency (Welch: 4 s Hann windows, half over each other).
            int seg = Mathf.Min(4 * rate, size / 2);
            var psd = Welch(raw, seg);
            // The filter, frequency by frequency: 1/sqrt(psd), eased in and out of the band.
            var filter = new double[size / 2 + 1];
            for (int k = 0; k <= size / 2; k++)
            {
                double f = k * (double)rate / size, j = f * seg / rate;
                int j0 = Math.Min((int)j, psd.Length - 2);
                double p = psd[j0] + (psd[j0 + 1] - psd[j0]) * (j - j0);
                filter[k] = p > 0.0 ? Band(f, low, high) / Math.Sqrt(p) : 0.0;
            }
            double[] Through(Func<int, double> sample, bool taper)
            {
                var re = new double[size]; var im = new double[size];
                double mean = 0.0;
                for (int i = 0; i < n; i++) mean += sample(i);
                mean /= n;
                for (int i = 0; i < n; i++) re[i] = (sample(i) - mean) * (taper ? Tukey(i, n, 0.1) : 1.0);
                Fft(re, im, false);
                for (int k = 0; k <= size / 2; k++)
                {
                    re[k] *= filter[k]; im[k] *= filter[k];
                    if (k > 0 && k < size / 2) { re[size - k] *= filter[k]; im[size - k] *= filter[k]; }
                }
                Fft(re, im, true);
                return re;
            }
            var data = Through(i => raw[i], true);
            // The model at each sample (this detector's time from its peak), eased in from where it starts.
            double ModelAt(Func<double, double> h, int i)
            {
                double t = start + i / (double)rate - gps - arrival;
                if (t < modelFrom) return 0.0;
                double ease = Mathf.Clamp01((float)((t - modelFrom) / (0.2 * Math.Max(1e-3, -modelFrom))));
                return h(t) * (0.5 - 0.5 * Math.Cos(Math.PI * ease));
            }
            var mc = Through(i => ModelAt(model, i), false);
            var ms = Through(i => ModelAt(quadrature, i), false);
            int Index(double sceneTime) => (int)Math.Round((sceneTime + gps - start) * rate);
            // Where the model meets the recording best: its two quadratures' match, moved sample by sample.
            int edge = rate, peakAt = Index(arrival), reach = (int)Math.Round(search * rate);
            int s0 = Math.Max(edge, Index(arrival - 0.25)), s1 = Math.Min(n - edge, Index(arrival + 0.04));
            int best = 0; double bestMatch = -1.0;
            for (int shift = -reach; shift <= reach; shift++)
            {
                double cc = 0, cs = 0, nc = 0, ns = 0;
                for (int i = s0; i < s1; i++)
                {
                    int at = i + shift; if (at < edge || at >= n - edge) continue;
                    cc += data[at] * mc[i]; cs += data[at] * ms[i]; nc += mc[i] * mc[i]; ns += ms[i] * ms[i];
                }
                double match = (nc > 0 ? cc * cc / nc : 0) + (ns > 0 ? cs * cs / ns : 0);
                if (match > bestMatch) { bestMatch = match; best = shift; }
            }
            // The noise's spread, away from the event (the first and last quarters of the file, less their edges).
            double sum = 0; int count = 0;
            for (int i = edge; i < n / 4; i++) { sum += data[i] * data[i]; count++; }
            for (int i = 3 * n / 4; i < n - edge; i++) { sum += data[i] * data[i]; count++; }
            double sigma = Math.Sqrt(sum / Math.Max(1, count));
            // Its amplitude and phase there: the least squares of a*cos + b*sin over the fit's span; and the fitted
            // model's peak.
            double a = 0, b = 0, fitted = 0;
            void Fit(int by)
            {
                int f0 = Math.Max(edge, Index(arrival + fitFrom)), f1 = Math.Min(n - edge - Math.Abs(by), Index(arrival + fitTo));
                double scc = 0, sss = 0, scs = 0, dc = 0, ds = 0;
                for (int i = f0; i < f1; i++)
                {
                    int at = i + by; if (at < edge || at >= n - edge) continue;
                    scc += mc[i] * mc[i]; sss += ms[i] * ms[i]; scs += mc[i] * ms[i]; dc += data[at] * mc[i]; ds += data[at] * ms[i];
                }
                double det = scc * sss - scs * scs;
                a = b = 0;
                if (det > 1e-9 * scc * sss) { a = (dc * sss - ds * scs) / det; b = (ds * scc - dc * scs) / det; }   // (relative: the model is in strain, some 1e-21)
                fitted = 0;
                for (int i = Math.Max(edge, peakAt - rate / 2); i < Math.Min(n - edge, peakAt + rate / 10); i++) fitted = Math.Max(fitted, Math.Abs(a * mc[i] + b * ms[i]));
            }
            Fit(best);
            // A model that does not stand out of the noise was fitted to the noise, and its time with it: the recording
            // stays at its own time (a chirp of two neutron stars, long and faint, is seen in the Q-transform, not here).
            if (fitted < Faint * sigma && best != 0) { best = 0; Fit(0); }
            // Of the fitted model's peak; a model fitted fainter than the noise keeps its own size against it.
            double scale = 1.0 / Math.Max(Math.Max(fitted, 1.5 * sigma), 1e-30);
            int k0 = Math.Max(edge, Index(keepFrom) + best), k1 = Math.Min(n - edge, Index(keepTo) + best);
            int m = Math.Max(0, k1 - k0);
            var result = new Cleaned { code = code, file = file, rate = rate, low = low, high = high, shift = best / (double)rate, clarity = (float)(fitted / Math.Max(sigma, 1e-30)), x = new float[m], y = new float[m], model = new float[m] };
            for (int j = 0; j < m; j++)
            {
                int at = k0 + j, mine = at - best;
                // (The recording's sample at, shown at the model's time.)
                result.x[j] = (float)(start + mine / (double)rate - gps);
                result.y[j] = (float)(data[at] * scale);
                result.model[j] = mine >= 0 && mine < n ? (float)((a * mc[mine] + b * ms[mine]) * scale) : 0f;
            }
            return result;
        }

        // A band eased in over the octave's fifth below low and out over a fifth above high.
        static double Band(double f, double low, double high)
        {
            if (f <= 0.8 * low || f >= 1.25 * high) return 0.0;
            if (f < low) return 0.5 - 0.5 * Math.Cos(Math.PI * (f - 0.8 * low) / (0.2 * low));
            if (f > high) return 0.5 + 0.5 * Math.Cos(Math.PI * (f - high) / (0.25 * high));
            return 1.0;
        }

        static double Tukey(int i, int n, double alpha)
        {
            double edge = alpha * (n - 1) / 2.0;
            if (i < edge) return 0.5 * (1 - Math.Cos(Math.PI * i / edge));
            if (i > n - 1 - edge) return 0.5 * (1 - Math.Cos(Math.PI * (n - 1 - i) / edge));
            return 1.0;
        }

        /// <summary>Welch's average power at each of a window's frequencies (seg/2 + 1 of them): Hann windows of
        /// <paramref name="seg"/> samples (a power of two), each half over the last.</summary>
        public static double[] Welch(float[] x, int seg)
        {
            var power = new double[seg / 2 + 1];
            var re = new double[seg]; var im = new double[seg];
            int windows = 0;
            for (int from = 0; from + seg <= x.Length; from += seg / 2)
            {
                double mean = 0; for (int i = 0; i < seg; i++) mean += x[from + i]; mean /= seg;
                for (int i = 0; i < seg; i++) { re[i] = (x[from + i] - mean) * (0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / seg)); im[i] = 0.0; }
                Fft(re, im, false);
                for (int k = 0; k <= seg / 2; k++) power[k] += re[k] * re[k] + im[k] * im[k];
                windows++;
            }
            if (windows > 0) for (int k = 0; k < power.Length; k++) power[k] /= windows;
            return power;
        }

        /// <summary>A Fourier transform in place (radix 2: the length a power of two); the inverse divides by the length.</summary>
        public static void Fft(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double angle = 2.0 * Math.PI / len * (inverse ? 1 : -1), wr = Math.Cos(angle), wi = Math.Sin(angle);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1.0, ci = 0.0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                        double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
                    }
                }
            }
            if (inverse) for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
        }
    }
}
