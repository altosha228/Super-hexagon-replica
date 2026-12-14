using System;
using System.Collections.Generic;
using UnityEngine;

public class IntensityAnalyzer : MonoBehaviour
{
    public AudioSource source;   // клип: Load Type = Decompress On Load

    [Header("Признаки")]
    public float kickRiseThreshold = 0.5f; // чувствительность детектора ударов кика

    [Header("Секции")]
    public float sectionWindowSec = 4f;    // окно для пульсации
    public float minSectionSec    = 3f;    // мин. длина секции
    public float segPenalty       = 0.01f; // выше -> меньше секций, ниже -> больше
    public float kickSegWeight    = 1.5f;  // вес плотности кика при поиске границ
    public float snapSec          = 0.6f;  // радиус подгонки границы под резкий скачок
    public float leadSec          = 0.12f; // подъём ДО дропа
    public float releaseSec       = 0.5f;  // плавность спада

    [Header("Состав уровня секции")]
    public float kickLevelWeight = 0.30f;  // доля плотности кика (остальное делится ниже)
    public float fluxW  = 0.20f;           // поток спектра
    public float hatW   = 0.20f;           // плотность хэтов
    public float bassW  = 0.10f;           // энергия баса
    public float loudW  = 0.10f;           // громкость
    public float midW   = 0.40f;           // голосовая полоса 500-3000 Гц

    [Header("Растяжка уровней")]
    public float levelRefMinSec = 8f;      // секции короче не участвуют в растяжке
    [Range(0, 0.5f)] public float levelLowPct  = 0.10f; // этот перцентиль -> 0.1
    [Range(0.5f, 1)] public float levelHighPct = 0.90f; // этот перцентиль -> 1.0

    [Header("Микс")]
    [Range(0, 1)] public float pulseAmount = 0.25f;

    public float MusicIntensity { get; private set; } // главный выход
    public float SectionLevel   { get; private set; } // ступеньки
    public float Pulse          { get; private set; } // быстрая часть 0..1

    const int FFT = 2048, HOP = 1024, NF = 6;
    float[] _section, _pulse;
    float _frameDur, _frameOffset;

    void Start() { Analyze(source.clip); }

    void Update()
    {
        if (_section == null) return;
        float t = source.timeSamples / (float)source.clip.frequency;
        float f = (t - _frameOffset) / _frameDur;
        SectionLevel = Sample(_section, f);
        Pulse = Sample(_pulse, f);
        MusicIntensity = Mathf.Clamp01(SectionLevel + (Pulse - 0.5f) * pulseAmount);
    }

    static float Sample(float[] a, float f)
    {
        f = Mathf.Clamp(f, 0, a.Length - 1.001f);
        int i = (int)f;
        return Mathf.Lerp(a[i], a[i + 1], f - i);
    }

    void Analyze(AudioClip clip)
    {
        int ch = clip.channels, sr = clip.frequency;
        var data = new float[clip.samples * ch];
        clip.GetData(data, 0);
        var mono = new float[clip.samples];
        for (int i = 0; i < mono.Length; i++)
        {
            float s = 0;
            for (int c = 0; c < ch; c++) s += data[i * ch + c];
            mono[i] = s / ch;
        }

        int n = (mono.Length - FFT) / HOP + 1;
        _frameDur = (float)HOP / sr;
        _frameOffset = FFT * 0.5f / sr;
        float binHz = (float)sr / FFT;
        int kLo = Mathf.Max(1, (int)(30 / binHz)), kHi = (int)(120 / binHz); // кик (удары)
        int bHi = (int)(150 / binHz);                                         // кик (энергия)
        int hLo = (int)(2000 / binHz), hHi = (int)(6000 / binHz);             // хэты/верха
        int mLo = Mathf.Max(1, (int)(500 / binHz)), mHi = (int)(3000 / binHz); // голос

        var loud = new float[n];
        var kickP = new double[n];
        var kickMag = new float[n];
        var midMag = new float[n];
        var fluxAll = new float[n];
        var fluxHat = new float[n];
        var re = new float[FFT]; var im = new float[FFT];
        var prev = new float[FFT / 2];

        for (int i = 0; i < n; i++)
        {
            double e = 0;
            for (int k = 0; k < FFT; k++)
            {
                float x = mono[i * HOP + k];
                e += x * x;
                re[k] = x * (0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * k / FFT)); // Hann
                im[k] = 0;
            }
            loud[i] = (float)Math.Sqrt(e / FFT);
            Fft(re, im);
            float fl = 0, fh = 0, km = 0, mm = 0; double kp = 0;
            for (int k = 0; k < FFT / 2; k++)
            {
                float sp = Mathf.Sqrt(re[k] * re[k] + im[k] * im[k]) / FFT;
                float mg = Mathf.Log(1f + 100f * sp);
                float df = i == 0 ? 0 : Mathf.Max(0, mg - prev[k]);
                prev[k] = mg;
                fl += df;
                if (k >= hLo && k <= hHi) fh += df;
                if (k >= kLo && k <= kHi) kp += sp * sp;
                if (k >= kLo && k <= bHi) km += mg;
                if (k >= mLo && k <= mHi) mm += mg;
            }
            fluxAll[i] = fl; fluxHat[i] = fh; kickP[i] = kp; kickMag[i] = km; midMag[i] = mm;
        }

        // --- плотность ударов кика (30-120 Гц, ~2 с) ---
        var kickOn = new float[n];
        double prevLog = 0;
        for (int i = 0; i < n; i++)
        {
            double lg = Math.Log(kickP[i] + 1e-9);
            double rise = i == 0 ? 0 : Math.Max(0, lg - prevLog);
            prevLog = lg;
            kickOn[i] = rise > kickRiseThreshold ? 1f : 0f;
        }
        var kickRate = Box(kickOn, 2.0f, _frameDur); Norm(kickRate);

        // --- плотность хэтов (пики flux в 2-6 кГц, ~1.5 с) ---
        var hs = (float[])fluxHat.Clone(); Array.Sort(hs);
        float hth = hs[(int)(n * 0.7f)];
        var hatPk = new float[n];
        for (int i = 1; i < n - 1; i++)
            if (fluxHat[i] > hth && fluxHat[i] >= fluxHat[i - 1] && fluxHat[i] >= fluxHat[i + 1]) hatPk[i] = 1f;
        var hatDens = Box(hatPk, 1.5f, _frameDur); Norm(hatDens);

        var fluxN = (float[])fluxAll.Clone(); Norm(fluxN);       // мгновенный flux (для пульсации)
        var fluxS = Box(fluxAll, 1.0f, _frameDur); Norm(fluxS);  // сглаженный flux (для секций)
        var mid = Box(midMag, 0.5f, _frameDur); Norm(mid);       // голосовая полоса
        Norm(loud); Norm(kickMag);

        // шесть признаков: 0 плотность кика, 1 flux, 2 хэты, 3 бас, 4 громкость, 5 голос
        var feat = new float[NF][] { kickRate, fluxS, hatDens, kickMag, loud, mid };

        // уровень каждого кадра: плотность кика + взвешенное среднее остальных
        float wk = Mathf.Clamp01(kickLevelWeight);
        float wSum = Mathf.Max(1e-6f, fluxW + hatW + bassW + loudW + midW);
        var score = new float[n];
        for (int i = 0; i < n; i++)
            score[i] = wk * kickRate[i] + (1 - wk) *
                (fluxW * fluxS[i] + hatW * hatDens[i] + bassW * kickMag[i] + loudW * loud[i] + midW * mid[i]) / wSum;

        // префиксные суммы уровня для быстрых средних
        var ps = new double[n + 1];
        for (int i = 0; i < n; i++) ps[i + 1] = ps[i] + score[i];
        Func<int, int, float> mean = (p, q) =>
        {
            p = Mathf.Clamp(p, 0, n - 1); q = Mathf.Clamp(q, p + 1, n);
            return (float)((ps[q] - ps[p]) / (q - p));
        };

        // --- сегментация: DP по всем признакам сразу ---
        int W = Mathf.Max(2, (int)(sectionWindowSec / _frameDur));
        const float BLK = 0.25f;
        int B = Mathf.Max(1, Mathf.RoundToInt(BLK / _frameDur));
        int m = n / B;
        var wf = new double[NF] { kickSegWeight, 1, 1, 1, 1, 1 };
        var P1 = new double[NF][]; var P2 = new double[NF][];
        for (int f = 0; f < NF; f++)
        {
            P1[f] = new double[m + 1]; P2[f] = new double[m + 1];
            for (int j = 0; j < m; j++)
            {
                double sum = 0;
                for (int k = 0; k < B; k++) sum += feat[f][j * B + k];
                sum /= B;
                P1[f][j + 1] = P1[f][j] + sum; P2[f][j + 1] = P2[f][j] + sum * sum;
            }
        }
        Func<int, int, double> sse = (p, q) =>
        {
            double tot = 0;
            for (int f = 0; f < NF; f++)
            {
                double sm = P1[f][q] - P1[f][p];
                tot += wf[f] * (P2[f][q] - P2[f][p] - sm * sm / (q - p));
            }
            return tot;
        };
        int minLen = Mathf.Max(1, Mathf.RoundToInt(minSectionSec / BLK));
        double pen = segPenalty * sse(0, m);

        var best = new double[m + 1]; var prevCut = new int[m + 1];
        for (int j = 1; j <= m; j++)
        {
            best[j] = double.MaxValue;
            for (int i = 0; i <= j - minLen; i++)
            {
                if (best[i] == double.MaxValue) continue;
                double cost = best[i] + sse(i, j) + pen;
                if (cost < best[j]) { best[j] = cost; prevCut[j] = i; }
            }
        }
        var cuts = new List<int>();
        for (int j = m; j > 0; j = prevCut[j]) cuts.Add(j);
        cuts.Reverse(); // последний элемент = m (конец трека)

        // подгоняем каждую границу под самый резкий скачок уровня
        int snap = Mathf.RoundToInt(snapSec / _frameDur);
        int sw = Mathf.Max(2, Mathf.RoundToInt(0.25f / _frameDur));
        var bounds = new List<int> { 0 };
        for (int qd = 0; qd < cuts.Count - 1; qd++)
        {
            int f0 = cuts[qd] * B, bestF = f0; float bestD = -1;
            for (int i = Mathf.Max(sw, f0 - snap); i <= Mathf.Min(n - sw, f0 + snap); i++)
            {
                float dd = Mathf.Abs(mean(i, i + sw) - mean(i - sw, i));
                if (dd > bestD) { bestD = dd; bestF = i; }
            }
            if (bestF - bounds[bounds.Count - 1] >= B) bounds.Add(bestF);
        }
        bounds.Add(n);

        // уровни секций; растяжка по перцентилям, взвешенным по длительности секций
        int S = bounds.Count - 1;
        var lvl = new float[S];
        int refMin = (int)(levelRefMinSec / _frameDur);
        var refL = new List<KeyValuePair<float, int>>();
        for (int s = 0; s < S; s++)
        {
            lvl[s] = mean(bounds[s], bounds[s + 1]);
            int len = bounds[s + 1] - bounds[s];
            if (len >= refMin) refL.Add(new KeyValuePair<float, int>(lvl[s], len));
        }
        float lo = 0, hi = 1;
        if (refL.Count > 0)
        {
            refL.Sort((u, v) => u.Key.CompareTo(v.Key));
            long tot = 0; foreach (var r in refL) tot += r.Value;
            lo = WPct(refL, tot, levelLowPct);
            hi = WPct(refL, tot, levelHighPct);
        }
        for (int s = 0; s < S; s++)
            lvl[s] = Mathf.Clamp01(0.1f + 0.9f * (hi - lo > 1e-4f ? (lvl[s] - lo) / (hi - lo) : 0.5f));

        // ступеньки с опережением + асимметричное сглаживание
        int lead = (int)(leadSec / _frameDur);
        var step = new float[n];
        for (int s = 0; s < S; s++)
        {
            int a0 = s == 0 ? 0 : Mathf.Max(0, bounds[s] - lead);
            int e0 = s == S - 1 ? n : Mathf.Max(0, bounds[s + 1] - lead);
            for (int i = a0; i < e0; i++) step[i] = lvl[s];
        }
        float aAtt = 1 - Mathf.Exp(-_frameDur / 0.04f);
        float aRel = 1 - Mathf.Exp(-_frameDur / releaseSec);
        _section = new float[n + 1];
        float y = step[0];
        for (int i = 0; i < n; i++)
        {
            y += (step[i] - y) * (step[i] > y ? aAtt : aRel);
            _section[i] = y;
        }
        _section[n] = y;

        // быстрая пульсация: мгновенная "ударность" минус локальное среднее
        var punch = new float[n];
        var psP = new double[n + 1];
        for (int i = 0; i < n; i++)
        {
            punch[i] = 0.5f * fluxN[i] + 0.3f * loud[i] + 0.2f * kickMag[i];
            psP[i + 1] = psP[i] + punch[i];
        }
        _pulse = new float[n + 1];
        float sh = punch[0], aSh = 1 - Mathf.Exp(-_frameDur / 0.08f);
        for (int i = 0; i < n; i++)
        {
            sh += (punch[i] - sh) * aSh;
            int pa = Mathf.Clamp(i - W / 2, 0, n - 1), pb = Mathf.Clamp(i + W / 2, pa + 1, n);
            float local = (float)((psP[pb] - psP[pa]) / (pb - pa));
            _pulse[i] = Mathf.Clamp01(0.5f + (sh - local) * 2f);
        }
        _pulse[n] = _pulse[n - 1];

        Debug.Log($"IntensityAnalyzer: {S} секций, границы (с): " +
                  string.Join(", ", bounds.ConvertAll(v => (v * _frameDur).ToString("F1"))) +
                  " | уровни: " + string.Join(", ", Array.ConvertAll(lvl, v => v.ToString("F2"))));
    }

    // перцентиль по списку (уровень, длительность), отсортированному по уровню
    static float WPct(List<KeyValuePair<float, int>> l, long tot, float q)
    {
        long acc = 0, target = (long)(tot * q);
        foreach (var r in l) { acc += r.Value; if (acc >= target) return r.Key; }
        return l[l.Count - 1].Key;
    }

    // скользящее среднее (окно sec, по центру)
    static float[] Box(float[] a, float sec, float frameDur)
    {
        int n = a.Length, k = Mathf.Max(1, (int)(sec / frameDur));
        var ps = new double[n + 1];
        for (int i = 0; i < n; i++) ps[i + 1] = ps[i] + a[i];
        var o = new float[n];
        for (int i = 0; i < n; i++)
        {
            int s0 = Mathf.Max(0, i - k / 2), e0 = Mathf.Min(n, i - k / 2 + k);
            o[i] = (float)((ps[e0] - ps[s0]) / k);
        }
        return o;
    }

    // перцентильная нормализация: p5 -> 0, p95 -> 1
    static void Norm(float[] a)
    {
        var c = (float[])a.Clone(); Array.Sort(c);
        float lo = c[(int)(c.Length * 0.05f)], hi = c[(int)(c.Length * 0.95f)];
        float d = Mathf.Max(hi - lo, 1e-6f);
        for (int i = 0; i < a.Length; i++) a[i] = Mathf.Clamp01((a[i] - lo) / d);
    }

    static void Fft(float[] re, float[] im)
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
            float ang = -2 * Mathf.PI / len, wr = Mathf.Cos(ang), wi = Mathf.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int u = i + k, v = i + k + len / 2;
                    float tr = re[v] * cr - im[v] * ci, ti = re[v] * ci + im[v] * cr;
                    re[v] = re[u] - tr; im[v] = im[u] - ti;
                    re[u] += tr; im[u] += ti;
                    float ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                }
            }
        }
    }
}