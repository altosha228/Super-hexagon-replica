using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class IntensityAnalyzer : MonoBehaviour
{
    [Serializable]
    public class Settings
    {
        [Header("Признаки")]
        public float kickRiseThreshold = 7f; // чувствительность плотности кика (для уровня секций)

        [Header("Секции")]
        public float sectionWindowSec = 4f;    // окно для пульсации
        public float minSectionSec    = 3f;    // мин. длина секции
        public float segPenalty       = 0.005f; // выше -> меньше секций, ниже -> больше
        public float kickSegWeight    = 1.5f;  // вес плотности кика при поиске границ
        public float snapSec          = 3.5f;  // радиус подгонки границы под резкий скачок
        public float leadSec          = 0.12f; // подъём ДО дропа
        public float releaseSec       = 0.5f;  // плавность спада

        [Header("Состав уровня секции")]
        public float kickLevelWeight = 0.10f;  // доля плотности кика (0.30 для Hana ni Kaze)
        public float fluxW  = 0.10f;           // поток спектра
        public float hatW   = 0.10f;           // плотность хэтов
        public float bassW  = 0.15f;           // энергия баса
        public float loudW  = 0.25f;           // громкость
        public float midW   = 0.40f;           // голосовая полоса 500-3000 Гц

        [Header("Растяжка уровней")]
        public float levelRefMinSec = 8f;      // секции короче не участвуют в растяжке
        [Range(0, 0.5f)] public float levelLowPct  = 0.10f; // этот перцентиль -> 0.1
        [Range(0.5f, 1)] public float levelHighPct = 0.75f; // этот перцентиль -> 1.0

        [Header("Бочка (пульс)")]
        public float kickLoHz        = 19.5f;    // нижняя граница полосы бочки
        public float kickHiHz        = 38.6f;   // верхняя граница полосы бочки
        public float kickRiseDb      = 10.4f;     // насколько резко должна вырасти огибающая (дБ). Выше -> меньше ударов
        public float kickMinGapSec   = 0.14f;  // мин. интервал между ударами
        public float kickFloorRel    = 0.61f;  // мин. громкость удара относительно p95 баса
        public float kickAttackSec   = 0.024f; // нарастание пульса
        public float kickDecaySec    = 0.18f;  // затухание пульса
        public float kickLeadSec     = 0.5f;     // >0 пульс раньше звука, <0 позже

        public Settings Clone() { return (Settings)MemberwiseClone(); }
    }

    [Serializable]
    public class LevelOverride
    {
        public LevelData level;
        public Settings settings = new Settings();
    }

    public AudioSource source;
    public LevelManager levelManager;
    [Range(0, 1)] public float pulseAmount = 0.25f;

    [Header("Настройки анализа")]
    public Settings defaultSettings = new Settings();
    [Tooltip("Свои настройки для конкретных уровней (треков)")]
    public List<LevelOverride> overrides = new List<LevelOverride>();

    public float MusicIntensity { get; private set; }
    public float SectionLevel   { get; private set; }
    public float Pulse          { get; private set; }
    /// <summary>0..1, резкий всплеск на каждый удар бочки, потом затухание. Считается по времени трека.</summary>
    public float KickPulse      { get; private set; }

    private class BakedTrack
    {
        public float[] section;
        public float[] pulse;
        public float[] kickTimes;
        public float[] kickStr;
        public float kickAttack, kickDecay, kickLead;
        public float frameDur;
        public float frameOffset;
        public string info;
    }

    private readonly Dictionary<AudioClip, BakedTrack> _cache = new Dictionary<AudioClip, BakedTrack>();
    private readonly HashSet<AudioClip> _inProgress = new HashSet<AudioClip>();
    private BakedTrack _current;
    private AudioClip _pendingClip;

    void Awake()
    {
        if (levelManager == null)
            levelManager = GetComponent<LevelManager>();

        if (levelManager != null && levelManager.levels != null)
        {
            foreach (var lvl in levelManager.levels)
                PrebakeAsync(lvl);
        }
    }

    Settings GetSettings(AudioClip clip, LevelData level = null)
    {
        // Сначала ищем оверрайд по родному треку (чтобы трек звучал одинаково на любом уровне)
        if (clip != null)
        {
            foreach (var o in overrides)
                if (o != null && o.level != null && o.level.music == clip && o.settings != null)
                    return o.settings.Clone();
        }

        // Если для этого трека нет своего оверрайда, проверяем по самому уровню
        if (level != null)
        {
            foreach (var o in overrides)
                if (o != null && o.level == level && o.level.music == clip && o.settings != null)
                    return o.settings.Clone();
        }

        return defaultSettings.Clone();
    }

    public void PrebakeAsync(LevelData level)
    {
        if (level == null || level.music == null) return;
        PrebakeAsync(level.music, level);
    }

    public void PrebakeAsync(AudioClip clip, LevelData level = null)
    {
        if (clip == null || _cache.ContainsKey(clip) || _inProgress.Contains(clip))
            return;

        int ch = clip.channels;
        int sr = clip.frequency;
        var data = new float[clip.samples * ch];
        clip.GetData(data, 0); // единственный вызов, который должен быть в главном потоке

        Settings st = GetSettings(clip, level);
        string clipName = clip.name;

        _inProgress.Add(clip);

        Task.Run(() => ComputeTrack(data, ch, sr, st))
            .ContinueWith(t =>
            {
                _inProgress.Remove(clip);
                if (t.Status == TaskStatus.RanToCompletion && t.Result != null)
                {
                    _cache[clip] = t.Result;
                    Debug.Log($"IntensityAnalyzer [{clipName}]: {t.Result.info}");
                    if (_pendingClip == clip)
                        _current = t.Result;
                }
                else if (t.IsFaulted)
                {
                    Debug.LogError($"IntensityAnalyzer [{clipName}] ошибка анализа: {t.Exception}");
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    public void SetLevel(LevelData level)
    {
        if (level == null || level.music == null) return;
        SetClip(level.music, level);
    }

    public void SetClip(AudioClip clip, LevelData settingsLevel = null)
    {
        if (clip == null) return;
        _pendingClip = clip;

        if (_cache.TryGetValue(clip, out var baked))
        {
            _current = baked;
        }
        else
        {
            _current = null;
            PrebakeAsync(clip, settingsLevel);
        }
    }

    void Update()
    {
        if (_current == null || source == null || source.clip == null)
        {
            SectionLevel = 0f;
            Pulse = 0f;
            MusicIntensity = 0f;
            KickPulse = 0f;
            return;
        }

        float t = source.timeSamples / (float)source.clip.frequency;
        float f = (t - _current.frameOffset) / _current.frameDur;
        SectionLevel = Sample(_current.section, f);
        Pulse = Sample(_current.pulse, f);
        MusicIntensity = Mathf.Clamp01(SectionLevel + (Pulse - 0.5f) * pulseAmount);
        KickPulse = EvalKick(_current, t + _current.kickLead);
    }

    // пульс бочки как чистая функция времени трека (не зависит от FPS и от перемотки)
    static float EvalKick(BakedTrack b, float te)
    {
        var kt = b.kickTimes;
        if (kt == null || kt.Length == 0) return 0f;

        // последний удар, время которого <= te
        int lo = 0, hi = kt.Length - 1, idx = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            if (kt[mid] <= te) { idx = mid; lo = mid + 1; } else hi = mid - 1;
        }
        if (idx < 0) return 0f;

        float res = KickEnv(b, te - kt[idx], b.kickStr[idx]);
        if (idx > 0) res = Mathf.Max(res, KickEnv(b, te - kt[idx - 1], b.kickStr[idx - 1]));
        return res;
    }

    static float KickEnv(BakedTrack b, float dt, float strength)
    {
        float att = b.kickAttack > 1e-4f ? Mathf.Clamp01(dt / b.kickAttack) : 1f;
        float s = 0.6f + 0.4f * Mathf.Clamp01(strength);
        return s * att * Mathf.Exp(-dt / Mathf.Max(1e-3f, b.kickDecay));
    }

    static float Sample(float[] a, float f)
    {
        f = Mathf.Clamp(f, 0, a.Length - 1.001f);
        int i = (int)f;
        return Mathf.Lerp(a[i], a[i + 1], f - i);
    }

    // ================= анализ (выполняется в фоновом потоке) =================
    static BakedTrack ComputeTrack(float[] data, int ch, int sr, Settings st)
    {
        const int FFT = 2048, HOP = 1024, NF = 6;
        int sampleCount = data.Length / ch;
        var mono = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float s = 0;
            for (int c = 0; c < ch; c++) s += data[i * ch + c];
            mono[i] = s / ch;
        }

        int n = (mono.Length - FFT) / HOP + 1;
        if (n <= 2) return null;

        // удары бочки (отдельный проход по тому же моно-сигналу)
        float[] kickTimes, kickStr;
        DetectKicks(mono, sr, st, out kickTimes, out kickStr);

        float frameDur = (float)HOP / sr;
        float frameOffset = FFT * 0.5f / sr;
        float binHz = (float)sr / FFT;
        int kLo = Mathf.Max(1, (int)(30 / binHz)), kHi = (int)(120 / binHz);   // кик (удары, для уровня)
        int bHi = (int)(150 / binHz);                                           // кик (энергия)
        int hLo = (int)(2000 / binHz), hHi = (int)(6000 / binHz);               // хэты/верха
        int mLo = Mathf.Max(1, (int)(500 / binHz)), mHi = (int)(3000 / binHz);  // голос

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
            kickOn[i] = rise > st.kickRiseThreshold ? 1f : 0f;
        }
        var kickRate = Box(kickOn, 2.0f, frameDur); Norm(kickRate);

        // --- плотность хэтов (пики flux в 2-6 кГц, ~1.5 с) ---
        var hs = (float[])fluxHat.Clone(); Array.Sort(hs);
        float hth = hs[(int)(n * 0.7f)];
        var hatPk = new float[n];
        for (int i = 1; i < n - 1; i++)
            if (fluxHat[i] > hth && fluxHat[i] >= fluxHat[i - 1] && fluxHat[i] >= fluxHat[i + 1]) hatPk[i] = 1f;
        var hatDens = Box(hatPk, 1.5f, frameDur); Norm(hatDens);

        var fluxN = (float[])fluxAll.Clone(); Norm(fluxN);       // мгновенный flux (для пульсации)
        var fluxS = Box(fluxAll, 1.0f, frameDur); Norm(fluxS);   // сглаженный flux (для секций)
        var mid = Box(midMag, 0.5f, frameDur); Norm(mid);        // голосовая полоса
        Norm(loud); Norm(kickMag);

        // шесть признаков: 0 плотность кика, 1 flux, 2 хэты, 3 бас, 4 громкость, 5 голос
        var feat = new float[NF][] { kickRate, fluxS, hatDens, kickMag, loud, mid };

        // уровень каждого кадра: плотность кика + взвешенное среднее остальных
        float wk = Mathf.Clamp01(st.kickLevelWeight);
        float wSum = Mathf.Max(1e-6f, st.fluxW + st.hatW + st.bassW + st.loudW + st.midW);
        var score = new float[n];
        for (int i = 0; i < n; i++)
            score[i] = wk * kickRate[i] + (1 - wk) *
                (st.fluxW * fluxS[i] + st.hatW * hatDens[i] + st.bassW * kickMag[i] +
                 st.loudW * loud[i] + st.midW * mid[i]) / wSum;

        // префиксные суммы уровня для быстрых средних
        var ps = new double[n + 1];
        for (int i = 0; i < n; i++) ps[i + 1] = ps[i] + score[i];
        Func<int, int, float> mean = (p, q) =>
        {
            p = Mathf.Clamp(p, 0, n - 1); q = Mathf.Clamp(q, p + 1, n);
            return (float)((ps[q] - ps[p]) / (q - p));
        };

        // --- сегментация: DP по всем признакам сразу ---
        int W = Mathf.Max(2, (int)(st.sectionWindowSec / frameDur));
        const float BLK = 0.25f;
        int B = Mathf.Max(1, Mathf.RoundToInt(BLK / frameDur));
        int m = n / B;
        if (m < 2) return null;
        var wf = new double[NF] { st.kickSegWeight, 1, 1, 1, 1, 1 };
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
        int minLen = Mathf.Max(1, Mathf.RoundToInt(st.minSectionSec / BLK));
        double pen = st.segPenalty * sse(0, m);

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

        // подгонка границ под резкий скачок уровня В ТУ ЖЕ СТОРОНУ, в какую уровень меняется на границе
        int snap = Mathf.RoundToInt(st.snapSec / frameDur);
        int sw = Mathf.Max(2, Mathf.RoundToInt(0.25f / frameDur));
        int i2 = Mathf.Max(1, Mathf.RoundToInt(2f / frameDur));
        int i4 = Mathf.Max(i2 + 1, Mathf.RoundToInt(4f / frameDur));
        var bounds = new List<int> { 0 };
        for (int qd = 0; qd < cuts.Count - 1; qd++)
        {
            int f0 = cuts[qd] * B, bestF = f0; float bestD = float.MinValue;
            float dir = mean(f0 + i2, f0 + i4) - mean(f0 - i4, f0 - i2);
            float sgn = Mathf.Abs(dir) < 1e-4f ? 0f : Mathf.Sign(dir);
            for (int i = Mathf.Max(sw, f0 - snap); i <= Mathf.Min(n - sw, f0 + snap); i++)
            {
                float dd = mean(i, i + sw) - mean(i - sw, i);
                float v = sgn == 0f ? Mathf.Abs(dd) : dd * sgn;
                if (v > bestD) { bestD = v; bestF = i; }
            }
            if (bestF - bounds[bounds.Count - 1] >= B) bounds.Add(bestF);
        }
        bounds.Add(n);

        // уровни секций; растяжка по перцентилям, взвешенным по длительности секций
        int S = bounds.Count - 1;
        var lvl = new float[S];
        int refMin = (int)(st.levelRefMinSec / frameDur);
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
            lo = WPct(refL, tot, st.levelLowPct);
            hi = WPct(refL, tot, st.levelHighPct);
        }
        for (int s = 0; s < S; s++)
            lvl[s] = Mathf.Clamp01(0.1f + 0.9f * (hi - lo > 1e-4f ? (lvl[s] - lo) / (hi - lo) : 0.5f));

        // ступеньки с опережением + асимметричное сглаживание
        int lead = (int)(st.leadSec / frameDur);
        var step = new float[n];
        for (int s = 0; s < S; s++)
        {
            int a0 = s == 0 ? 0 : Mathf.Max(0, bounds[s] - lead);
            int e0 = s == S - 1 ? n : Mathf.Max(0, bounds[s + 1] - lead);
            for (int i = a0; i < e0; i++) step[i] = lvl[s];
        }
        float aAtt = 1 - Mathf.Exp(-frameDur / 0.04f);
        float aRel = 1 - Mathf.Exp(-frameDur / st.releaseSec);
        var section = new float[n + 1];
        float y = step[0];
        for (int i = 0; i < n; i++)
        {
            y += (step[i] - y) * (step[i] > y ? aAtt : aRel);
            section[i] = y;
        }
        section[n] = y;

        // быстрая пульсация: мгновенная "ударность" минус локальное среднее
        var punch = new float[n];
        var psP = new double[n + 1];
        for (int i = 0; i < n; i++)
        {
            punch[i] = 0.5f * fluxN[i] + 0.3f * loud[i] + 0.2f * kickMag[i];
            psP[i + 1] = psP[i] + punch[i];
        }
        var pulse = new float[n + 1];
        float sh = punch[0], aSh = 1 - Mathf.Exp(-frameDur / 0.08f);
        for (int i = 0; i < n; i++)
        {
            sh += (punch[i] - sh) * aSh;
            int pa = Mathf.Clamp(i - W / 2, 0, n - 1), pb = Mathf.Clamp(i + W / 2, pa + 1, n);
            float local = (float)((psP[pb] - psP[pa]) / (pb - pa));
            pulse[i] = Mathf.Clamp01(0.5f + (sh - local) * 2f);
        }
        pulse[n] = pulse[n - 1];

        string info = $"{S} секций, границы (с): " +
                      string.Join(", ", bounds.ConvertAll(v => (v * frameDur).ToString("F1"))) +
                      " | уровни: " + string.Join(", ", Array.ConvertAll(lvl, v => v.ToString("F2"))) +
                      $" | ударов бочки: {kickTimes.Length} (~{kickTimes.Length / Mathf.Max(1f, mono.Length / (float)sr):F1}/с)";

        return new BakedTrack
        {
            section = section,
            pulse = pulse,
            kickTimes = kickTimes,
            kickStr = kickStr,
            kickAttack = st.kickAttackSec,
            kickDecay = st.kickDecaySec,
            kickLead = st.kickLeadSec,
            frameDur = frameDur,
            frameOffset = frameOffset,
            info = info
        };
    }

    // ================= детектор ударов бочки =================
    // фильтр 35-110 Гц -> огибающая (12 мс) -> резкий рост над базой предыдущих 70 мс
    static void DetectKicks(float[] mono, int sr, Settings st, out float[] times, out float[] strengths)
    {
        times = new float[0]; strengths = new float[0];
        int hop = Math.Max(1, (int)(sr * 0.0025f));
        int m = mono.Length / hop;
        if (m < 60) return;

        var yv = (float[])mono.Clone();
        Biquad(yv, sr, true, st.kickLoHz);  Biquad(yv, sr, true, st.kickLoHz);
        Biquad(yv, sr, false, st.kickHiHz); Biquad(yv, sr, false, st.kickHiHz);

        var blk = new double[m];
        for (int j = 0; j < m; j++)
        {
            double s = 0; int a = j * hop;
            for (int k = 0; k < hop; k++) { double v = yv[a + k]; s += v * v; }
            blk[j] = s;
        }
        int wb = Math.Max(1, (int)Math.Round(0.012 * sr / hop));
        var env = new float[m];
        var le = new float[m];
        for (int j = 0; j < m; j++)
        {
            int a = Math.Max(0, j - wb / 2), b = Math.Min(m, j - wb / 2 + wb);
            double s = 0; for (int q = a; q < b; q++) s += blk[q];
            env[j] = (float)Math.Sqrt(s / ((double)wb * hop)) + 1e-6f;
            le[j] = 20f * (float)Math.Log10(env[j]);
        }

        float fd = (float)hop / sr;
        int nb = Math.Max(2, (int)(0.07f / fd));
        var rise = new float[m];
        for (int j = 0; j < m; j++)
        {
            float baseLv;
            if (j < nb) baseLv = le[0];
            else
            {
                int c = j - nb, a = Math.Max(0, c - nb / 2), b = Math.Min(m, c + nb / 2 + 1);
                float mn = float.MaxValue;
                for (int q = a; q < b; q++) if (le[q] < mn) mn = le[q];
                baseLv = mn;
            }
            rise[j] = le[j] - baseLv;
        }

        var sorted = (float[])env.Clone(); Array.Sort(sorted);
        float p95 = sorted[Math.Min(m - 1, (int)(m * 0.95f))];
        float floor = st.kickFloorRel * p95;

        int searchN = Math.Max(1, (int)(0.03f / fd));
        int gapN = Math.Max(1, (int)(st.kickMinGapSec / fd));
        var tl = new List<float>(); var sl = new List<float>();
        float last = -1f;
        int i = nb;
        while (i < m - searchN)
        {
            if (rise[i] >= st.kickRiseDb && env[i] > floor && rise[i] >= rise[i - 1])
            {
                int pk = i;
                for (int j = i; j <= i + searchN; j++) if (env[j] > env[pk]) pk = j;
                float t = i * fd;
                if (t - last >= st.kickMinGapSec)
                {
                    tl.Add(t);
                    sl.Add(Math.Min(1f, env[pk] / Math.Max(1e-6f, p95)));
                    last = t;
                }
                i = pk + gapN;
            }
            else i++;
        }
        times = tl.ToArray(); strengths = sl.ToArray();
    }

    // двухполюсный фильтр RBJ (Q = 0.7071), на месте
    static void Biquad(float[] x, int sr, bool highpass, float f0)
    {
        double w0 = 2 * Math.PI * f0 / sr, c = Math.Cos(w0), s = Math.Sin(w0);
        double al = s / (2 * 0.70710678);
        double b0, b1, b2;
        if (highpass) { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = (1 + c) / 2; }
        else          { b0 = (1 - c) / 2; b1 = 1 - c;    b2 = (1 - c) / 2; }
        double a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
        b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double xi = x[i];
            double yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = xi; y2 = y1; y1 = yi;
            x[i] = (float)yi;
        }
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