"""
SENSE / 0 の BGM と効果音を、波形から合成して WAV に書き出す（Docs/ImprovementPlan.md §5、2026-10-19）。

実行：python3 Tools/Audio/synth.py
出力：Assets/Resources/Audio/Bgm/<名前>.wav（ループ）と Assets/Resources/Audio/Sfx/<名前>.wav
      名前は Assets/Scripts/Core/SZAudio.cs の Sfx の列挙と、SceneBgm の表に合わせる。

方針：無人の感覚検査施設。旋律は使わず、低い持続音、空気の音、ときどき鳴る電子音で空気を作る。
      効果音は短く、乾いた電子音と、控えめな物の音。すべて numpy だけで作る（外部の素材を使わない）。
      聴覚の検査（ダルマ）には音を作らない（SZAudio が鳴らさない）。
"""
import os
import wave
import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Audio")
rng = np.random.default_rng(7)


# ════════════════════════════════════════════════════════════════════════════
# 基本の部品
# ════════════════════════════════════════════════════════════════════════════
def t_axis(sec):
    return np.arange(int(SR * sec)) / SR


def sine(f, sec, phase=0.0):
    t = t_axis(sec)
    f = np.broadcast_to(f, t.shape) if np.ndim(f) else f
    if np.ndim(f):
        return np.sin(2 * np.pi * np.cumsum(f) / SR + phase)
    return np.sin(2 * np.pi * f * t + phase)


def tri(f, sec):
    t = t_axis(sec)
    return 2 / np.pi * np.arcsin(np.sin(2 * np.pi * f * t))


def saw(f, sec, harmonics=24):
    t = t_axis(sec)
    out = np.zeros_like(t)
    for k in range(1, harmonics + 1):
        if f * k > SR / 2.2:
            break
        out += np.sin(2 * np.pi * f * k * t) / k
    return out * 0.6


def noise(sec):
    return rng.standard_normal(int(SR * sec))


def env_adsr(n, a=0.01, d=0.1, s=0.7, r=0.2, sec=None):
    sec = sec or n / SR
    t = np.arange(n) / SR
    e = np.ones(n) * s
    e[t < a] = t[t < a] / max(a, 1e-6)
    m = (t >= a) & (t < a + d)
    e[m] = 1 - (1 - s) * (t[m] - a) / max(d, 1e-6)
    rel = t > sec - r
    e[rel] *= np.clip((sec - t[rel]) / max(r, 1e-6), 0, 1)
    return e


def env_exp(n, decay):
    return np.exp(-np.arange(n) / SR / decay)


def lowpass(x, cutoff):
    """1 次のローパス（cutoff は Hz、配列でも可）。"""
    cutoff = np.broadcast_to(cutoff, x.shape)
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc = (1 - a[i]) * x[i] + a[i] * acc
        y[i] = acc
    return y


def lowpass_fast(x, cutoff):
    """一定の cutoff の 1 次ローパス（scipy なしで速く：指数移動平均を畳み込みで）。"""
    a = np.exp(-2 * np.pi * cutoff / SR)
    n = min(len(x), int(SR * 0.5))
    k = (1 - a) * a ** np.arange(n)
    return np.convolve(x, k)[: len(x)]


def highpass_fast(x, cutoff):
    return x - lowpass_fast(x, cutoff)


def bandpass(x, lo, hi):
    return lowpass_fast(highpass_fast(x, lo), hi)


def reverb(x, size=1.0, mix=0.3, damp=4000):
    """Schroeder 型の簡単な残響（くし形 4 本＋オールパス 2 本）。"""
    out = np.zeros(len(x) + int(SR * 2.5 * size))
    xx = np.concatenate([x, np.zeros(len(out) - len(x))])
    combs = [0.0297, 0.0371, 0.0411, 0.0437]
    for d in combs:
        dl = int(SR * d * size * 1.6)
        g = 0.84
        y = np.zeros_like(xx)
        for start in range(0, len(xx), dl):
            seg = xx[start:start + dl]
            prev = y[start - dl:start - dl + len(seg)] if start >= dl else np.zeros(len(seg))
            y[start:start + len(seg)] = seg + g * prev
        out += lowpass_fast(y, damp)
    out /= len(combs)
    for d, g in ((0.005, 0.7), (0.0017, 0.7)):
        dl = int(SR * d * size)
        y = np.zeros_like(out)
        buf = np.zeros_like(out)
        for start in range(0, len(out), dl):
            seg = out[start:start + dl]
            prevy = y[start - dl:start - dl + len(seg)] if start >= dl else np.zeros(len(seg))
            prevx = out[start - dl:start - dl + len(seg)] if start >= dl else np.zeros(len(seg))
            y[start:start + len(seg)] = -g * seg + prevx + g * prevy
        out = y
    dry = np.concatenate([x, np.zeros(len(out) - len(x))])
    return dry * (1 - mix) + out * mix


def delay(x, sec, fb=0.4, mix=0.3, tail=1.5):
    d = int(SR * sec)
    out = np.concatenate([x, np.zeros(int(SR * tail))])
    y = out.copy()
    for i in range(d, len(y)):
        y[i] += fb * y[i - d]
    return out * (1 - mix) + y * mix


def pan_stereo(x, width=0.0, seed=0):
    """
    モノラルを、わずかに広がったステレオにする。右チャンネルの「高い音だけ」を width 秒遅らせる。
    低い音まで遅らせると、55Hz などでは位相がほぼ逆になり、左右を混ぜた（モノラルの）再生で打ち消し合うため、
    250Hz より下は左右同じにする（2026-10-19）。
    """
    d = int(SR * width)
    lows = lowpass_fast(x, 250)
    highs = x - lows
    r_high = np.concatenate([np.zeros(d), highs[: len(highs) - d]]) if d > 0 else highs
    return np.stack([x, lows + r_high], axis=1)


def normalize(x, peak=0.85):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak


def make_loop(x, fade=2.0):
    """終わりの fade 秒を、始まりに重ねて、継ぎ目のないループにする。"""
    n = int(SR * fade)
    head, body, tail = x[:n], x[n:-n] if len(x) > 2 * n else x, x[-n:]
    w = np.linspace(0, 1, n)
    if x.ndim == 2:
        w = w[:, None]
    blended = tail * (1 - w) + head * w
    return np.concatenate([blended, x[n:-n]])


def write(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    x = np.clip(x, -1, 1)
    ch = 2 if x.ndim == 2 else 1
    data = (x * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(ch)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  {os.path.relpath(path, ROOT)}  {len(x) / SR:.2f}s  {os.path.getsize(path) // 1024} KB")


def sfx(name, x, peak=0.8):
    write(os.path.join(ROOT, "Sfx", name + ".wav"), normalize(x, peak))


def normalize_rms(x, db=-20.0, peak_limit=0.9):
    """聞こえ方の大きさ（RMS）をそろえる。ピークが peak_limit を超えるときは、そこで止める。"""
    rms = np.sqrt(np.mean(x ** 2)) + 1e-9
    g = 10 ** (db / 20) / rms
    g = min(g, peak_limit / (np.max(np.abs(x)) + 1e-9))
    return x * g


def bgm(name, x, db=-20.0):
    """BGM は、曲ごとの聞こえ方の大きさ（RMS）を -20 dB にそろえる（2026-10-19：ゴミ箱だけ大きかった）。"""
    write(os.path.join(ROOT, "Bgm", name + ".wav"), normalize_rms(make_loop(x), db))


def tone(f, sec, kind="sine", a=0.005, decay=0.25, vol=1.0):
    n = int(SR * sec)
    w = {"sine": sine, "tri": tri}[kind](f, sec) if kind != "saw" else saw(f, sec)
    return w * env_exp(n, decay) * np.minimum(1, np.arange(n) / (SR * a + 1)) * vol


def seq(parts):
    """(開始秒, 波形) の並びを、ひとつの波形に重ねる。"""
    end = max(s + len(w) / SR for s, w in parts)
    out = np.zeros(int(SR * end) + 1)
    for s, w in parts:
        i = int(SR * s)
        out[i:i + len(w)] += w
    return out


# ════════════════════════════════════════════════════════════════════════════
# 効果音
# ════════════════════════════════════════════════════════════════════════════
def make_sfx():
    print("Sfx:")
    # UI：乾いた電子音
    # UI の音は短く鋭いので、ピークを下げて他の効果音と聞こえ方をそろえる
    sfx("UiMove", tone(1760, 0.05, decay=0.02, vol=0.5), 0.3)
    sfx("UiSelect", seq([(0, tone(1320, 0.08, decay=0.04)), (0.06, tone(1980, 0.12, decay=0.06))]), 0.35)
    sfx("UiBack", seq([(0, tone(1320, 0.08, decay=0.04)), (0.06, tone(880, 0.12, decay=0.06))]), 0.35)
    # 段階：上がる 3 音（完全 5 度の積み重ね）、ミス：低く鈍い音
    sfx("StageClear", reverb(seq([(0.0, tone(880, 0.4, decay=0.18)), (0.09, tone(1320, 0.4, decay=0.18)),
                                  (0.18, tone(1760, 0.7, decay=0.35))]), 0.6, 0.25))
    m = int(SR * 0.5)
    buzz = (tri(110, 0.5) * 0.7 + tri(116.5, 0.5) * 0.5) * env_exp(m, 0.18)
    sfx("Miss", lowpass_fast(buzz, 1200), 0.7)
    sfx("PassReached", reverb(seq([(0, tone(660, 0.6, decay=0.3)), (0.14, tone(990, 0.9, decay=0.45))]), 0.8, 0.3))
    sfx("ExamEnd", reverb(seq([(0, tone(880, 1.2, decay=0.6)), (0.0, tone(660, 1.2, decay=0.6, vol=0.7)),
                               (0.0, tone(440, 1.4, decay=0.7, vol=0.6))]), 1.0, 0.35))
    # 検査官の合図：短い 2 つの電子音（声の前の合図）
    sfx("Examiner", seq([(0, tone(1046, 0.07, decay=0.03, vol=0.5)), (0.09, tone(1046, 0.07, decay=0.03, vol=0.35))]), 0.5)
    # 扉：空気の抜ける音＋滑る音
    n = int(SR * 1.2)
    hiss = bandpass(noise(1.2), 1500, 7000) * env_adsr(n, 0.05, 0.3, 0.4, 0.6, 1.2)
    slide = lowpass_fast(noise(1.2), 300) * env_adsr(n, 0.2, 0.4, 0.5, 0.4, 1.2) * 3
    sfx("DoorOpen", hiss * 0.6 + slide, 0.6)
    n = int(SR * 0.6)
    sfx("Enter", lowpass_fast(sine(55, 0.6) * env_exp(n, 0.2) + noise(0.6) * env_exp(n, 0.03) * 0.3, 900), 0.7)
    # 投げる・振る：風を切る音
    n = int(SR * 0.35)
    cut = np.linspace(800, 4000, n)
    sfx("Throw", bandpass(noise(0.35), 400, 3000) * np.sin(np.linspace(0, np.pi, n)) ** 2, 0.5)
    sfx("Swing", bandpass(noise(0.45), 300, 2500) * np.sin(np.linspace(0, np.pi, int(SR * 0.45))) ** 3, 0.6)
    # ゴミ箱に入る：軽い衝突と、短い確認音
    n = int(SR * 0.3)
    thunk = lowpass_fast(noise(0.3), 700) * env_exp(n, 0.04) * 2 + sine(140, 0.3) * env_exp(n, 0.06)
    sfx("BinIn", seq([(0, thunk), (0.12, tone(1568, 0.3, decay=0.12, vol=0.4))]), 0.7)
    # 輪がポールに入る：金属の響き（倍音が非整数）
    n = int(SR * 1.2)
    ring = sum(np.sin(2 * np.pi * f * t_axis(1.2)) * env_exp(n, d) * v
               for f, d, v in ((1240, 0.6, 1.0), (2905, 0.35, 0.5), (4410, 0.2, 0.3)))
    sfx("RingIn", reverb(ring, 0.6, 0.2), 0.6)
    sfx("RingMiss", lowpass_fast(noise(0.35), 500) * env_exp(int(SR * 0.35), 0.05) + sine(90, 0.35) * env_exp(int(SR * 0.35), 0.08), 0.6)
    # スイカ割り：打つ・足音・ソナー
    n = int(SR * 0.4)
    sfx("Hit", lowpass_fast(noise(0.4), 1500) * env_exp(n, 0.05) * 1.5 + sine(95, 0.4) * env_exp(n, 0.12), 0.8)
    n = int(SR * 0.18)
    sfx("Step", lowpass_fast(noise(0.18), 900) * env_exp(n, 0.03), 0.35)
    n = int(SR * 1.6)
    ping = sine(np.linspace(1250, 1150, n), 1.6) * env_exp(n, 0.35)
    sfx("Sonar", reverb(ping, 1.2, 0.45, damp=3000), 0.5)
    # 卓球：ラケット（木の音）と、台で弾む音
    n = int(SR * 0.12)
    sfx("PaddleHit", bandpass(noise(0.12), 600, 3500) * env_exp(n, 0.012) * 2 + sine(520, 0.12) * env_exp(n, 0.02), 0.7)
    sfx("Bounce", bandpass(noise(0.08), 1500, 6000) * env_exp(int(SR * 0.08), 0.008) + sine(2100, 0.08) * env_exp(int(SR * 0.08), 0.01) * 0.4, 0.5)
    # ダルマ（音は鳴らさないが、列挙の名前を空けないために、ごく小さな音を置く）
    sfx("Caught", tone(220, 0.2, decay=0.08, vol=0.3), 0.3)
    # エンディング：ランプが灯る（柔らかい電子音）と、最終扉（低いうなりが上がっていく）
    sfx("LampOn", reverb(seq([(0, tone(523.25, 1.5, decay=0.7)), (0.0, tone(784, 1.5, decay=0.7, vol=0.4))]), 1.2, 0.4), 0.55)
    n = int(SR * 4.0)
    rise = np.linspace(40, 80, n)
    rumble = sine(rise, 4.0) * 0.8 + sine(rise * 1.5, 4.0) * 0.3 + lowpass_fast(noise(4.0), 200) * 2
    air = bandpass(noise(4.0), 2000, 9000) * np.linspace(0, 1, n) ** 2 * 0.6
    sfx("FinalDoor", (rumble + air) * env_adsr(n, 1.0, 1.0, 0.9, 1.2, 4.0), 0.7)


# ════════════════════════════════════════════════════════════════════════════
# BGM（ループ）
# ════════════════════════════════════════════════════════════════════════════
def pad(freqs, sec, cutoff=1200, detune=0.003, vol=1.0):
    out = np.zeros(int(SR * sec))
    for f in freqs:
        for d in (-detune, 0, detune):
            out += saw(f * (1 + d), sec, harmonics=12)
    return lowpass_fast(out, cutoff) / (len(freqs) * 3) * vol


def slow_lfo(sec, rate, depth, base=1.0):
    return base + depth * np.sin(2 * np.pi * rate * t_axis(sec))


def air(sec, lo=200, hi=2500, vol=0.15):
    return bandpass(noise(sec), lo, hi) * vol


def chimes(sec, times, freqs, decay=1.5, vol=0.25):
    parts = []
    for tm, f in zip(times, freqs):
        parts.append((tm, tone(f, min(decay * 3, sec - tm), decay=decay, vol=vol)))
    x = seq(parts)
    out = np.zeros(int(SR * sec))
    out[: min(len(x), len(out))] = x[: len(out)]
    return out


def make_bgm():
    print("Bgm:")
    L = 48.0
    # タイトル：静かな和音の持続（A の短調の響き）と、遠くの電子音
    x = pad([110, 164.8, 220, 261.6], L, cutoff=900) * slow_lfo(L, 0.05, 0.25)
    x += air(L, 300, 1500, 0.05)
    x += chimes(L, [6, 19, 31, 43], [880, 659.3, 987.8, 880], decay=2.0, vol=0.15)
    st = reverb(x, 1.6, 0.35, damp=2500)[: int(SR * L)]
    bgm("Title", pan_stereo(st, 0.012))
    # ハブ：施設の空調のうなり（低い 5 度）と、8 秒ごとの柔らかい合図音
    x = (sine(55, L) * 0.6 + sine(82.4, L) * 0.3 + sine(110, L) * 0.15) * slow_lfo(L, 0.07, 0.15)
    x += air(L, 80, 600, 0.25) * slow_lfo(L, 0.03, 0.3)
    x += chimes(L, np.arange(4, L - 4, 8), [1046.5, 784, 1046.5, 880, 784, 1046.5], decay=1.2, vol=0.12)
    bgm("Hub", pan_stereo(reverb(x, 1.4, 0.3, damp=2000)[: int(SR * L)], 0.01))
    # 視覚（暗闇）：とても低いうなりと、遠くの風
    x = sine(41.2, L) * 0.7 * slow_lfo(L, 0.04, 0.3) + pad([82.4, 123.5], L, cutoff=300, vol=0.6)
    x += air(L, 100, 900, 0.2) * slow_lfo(L, 0.02, 0.5)
    bgm("Suikawari", pan_stereo(reverb(x, 1.8, 0.4, damp=1500)[: int(SR * L)], 0.015))
    # 距離感（ぼやけた視界）：ぼやけた和音（ゆっくり開閉するフィルター）
    cutoff_lfo = 500 + 400 * (0.5 + 0.5 * np.sin(2 * np.pi * 0.05 * t_axis(L)))
    raw = sum(saw(f, L, 10) for f in (98, 146.8, 196, 293.7)) / 4
    x = lowpass(raw, cutoff_lfo) * 0.8 + air(L, 400, 3000, 0.06)
    bgm("Gomibako", pan_stereo(reverb(x, 1.5, 0.45, damp=2200)[: int(SR * L)], 0.02))
    # 時間感覚（遅れ）：時を刻む音と、それが遅れて返ってくるこだま
    ticks = chimes(L, np.arange(0.5, L - 0.5, 1.0), [2093] * int(L), decay=0.03, vol=0.25)
    x = delay(ticks, 0.37, fb=0.45, mix=0.5, tail=0)[: int(SR * L)]
    x += pad([65.4, 98], L, cutoff=400, vol=0.5)
    bgm("Takkyu", pan_stereo(reverb(x, 1.0, 0.25)[: int(SR * L)], 0.008))
    # 奥行き（真上からの視点）：高い所の空気（広い残響の高い和音）
    x = pad([220, 329.6, 440, 554.4], L, cutoff=1600, vol=0.5) * slow_lfo(L, 0.03, 0.4)
    x += chimes(L, [3, 13, 23, 33, 43], [1318.5, 1760, 1318.5, 1975.5, 1760], decay=2.5, vol=0.12)
    bgm("Wanage", pan_stereo(reverb(x, 2.2, 0.5, damp=3500)[: int(SR * L)], 0.02))
    # 観測室：暗い持続音から、ゆっくり明るい和音へ揺れる（色が戻る場所）
    a = pad([87.3, 130.8, 174.6, 207.7], L, cutoff=700)             # F 短調
    b = pad([87.3, 130.8, 174.6, 220.0], L, cutoff=900)             # F 長調
    w = 0.5 + 0.5 * np.sin(2 * np.pi * t_axis(L) / L - np.pi / 2)
    x = a * (1 - w) + b * w + air(L, 200, 1200, 0.05)
    bgm("Ending", pan_stereo(reverb(x, 2.0, 0.45, damp=2000)[: int(SR * L)], 0.015))


if __name__ == "__main__":
    make_sfx()
    make_bgm()
    print("done")
