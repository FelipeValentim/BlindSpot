"""
Blindspot - gerador de SFX (offline, so numpy). Sintese em camadas + reverb de floresta por convolucao.
Gera varias variacoes por som em Assets/_Blindspot/Audio/SFX/<SoundId>_<n>.wav (mono, 16 bit, 44.1 kHz).
O BlindspotSceneBuilder carrega esses arquivos no SoundManager (prefixo = nome do enum SoundId).

Rodar com o Python do Blender (tem numpy):
  "D:/GameDev/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" Tools/Audio/bs_sfx.py
"""
import math, os, sys, wave
import numpy as np

SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "_Blindspot", "Audio", "SFX")
rng = np.random.default_rng(1337)

# ===================================================================================== DSP basico
def T(dur): return np.arange(int(dur * SR)) / SR
def noise(n): return rng.uniform(-1.0, 1.0, n)
def ramp(t, a): return np.clip(t / max(a, 1e-5), 0.0, 1.0)
def at(t, start): return np.where(t >= start, t - start, 0.0), (t >= start)

def biquad(x, kind, f, q=0.707):
    """Biquad (RBJ) com frequencia fixa ou variando no tempo (array por amostra; coeficientes a cada 32)."""
    n = len(x)
    f = np.broadcast_to(np.asarray(f, dtype=float), (n,))
    xs = x.tolist(); out = [0.0] * n
    x1 = x2 = y1 = y2 = 0.0
    for s in range(0, n, 32):
        w0 = 2 * math.pi * min(max(f[s], 20.0), SR * 0.45) / SR
        cs, sn = math.cos(w0), math.sin(w0); al = sn / (2 * q)
        if kind == "lp": b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = b0
        elif kind == "hp": b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = b0
        else: b0 = al; b1 = 0.0; b2 = -al                       # bp, pico 0 dB
        a0 = 1 + al; a1 = -2 * cs / a0; a2 = (1 - al) / a0
        b0 /= a0; b1 /= a0; b2 /= a0
        for i in range(s, min(s + 32, n)):
            xi = xs[i]
            yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
            x2 = x1; x1 = xi; y2 = y1; y1 = yi
            out[i] = yi
    return np.array(out)

def lp(x, f, q=0.707): return biquad(x, "lp", f, q)
def hp(x, f, q=0.707): return biquad(x, "hp", f, q)
def bp(x, f, q=2.0): return biquad(x, "bp", f, q)

def sweep(t, f0, f1, k):
    """Frequencia caindo exponencialmente de f0 para f1 (k = velocidade)."""
    return f1 + (f0 - f1) * np.exp(-t * k)

def osc(freq, shape="sin"):
    ph = np.cumsum(freq) / SR
    if shape == "saw": return 2.0 * (ph % 1.0) - 1.0
    return np.sin(2 * np.pi * ph)

def modes(t, freqs, decays, amps):
    """Ressonancia metalica/madeira: soma de senoides amortecidas (parciais inarmonicos)."""
    y = np.zeros_like(t)
    for f, d, a in zip(freqs, decays, amps):
        y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t * d)
    return y

def place(buf, sig, start):
    i = max(0, int(start * SR)); j = min(len(buf), i + len(sig))
    if i < len(buf): buf[i:j] += sig[: j - i]
    return buf

def conv(a, b):
    n = len(a) + len(b) - 1; N = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(a, N) * np.fft.rfft(b, N), N)[:n]

def sat(x, drive): return np.tanh(x * drive) / math.tanh(drive)

_ir_cache = {}
def forest_ir(length=1.8, decay=3.0, echoes=((0.17, 0.32), (0.38, 0.2), (0.71, 0.1)), seed=0):
    """Resposta ao impulso 'ar livre na floresta': cauda difusa abafada + ecos da linha das arvores."""
    key = (length, decay, echoes, seed)
    if key in _ir_cache: return _ir_cache[key]
    t = T(length)
    tail = noise(len(t)) * np.exp(-t * decay) * ramp(t, 0.025) * 0.18
    tail = lp(tail, sweep(t, 5200, 700, 2.5))                 # agudos morrem primeiro (folhagem absorve)
    ir = tail
    for dt, g in echoes:                                      # ecos borrados (reflexao difusa em troncos)
        burst = noise(int(0.035 * SR)) * np.hanning(int(0.035 * SR)) * g * 0.35
        place(ir, lp(burst, 2200), dt)
    _ir_cache[key] = ir
    return ir

# Ar livre: sem paredes nao ha cauda difusa longa — o som fica seco e so volta um eco fraco da linha das arvores.
# OPEN_AIR escala toda a reverberacao (1.0 = floresta densa/abafada; ~0.2 = campo aberto).
OPEN_AIR = 0.2
SYNTH_ALL = False      # True = sobrescreve tambem os slots gravados (comparacao)
RECORDED = {"ShootPistol", "ShootSMG", "ShootShotgun", "ShootRifle", "MagOut", "MagIn", "BoltRack", "ShellInsert",
            "PumpAction", "EmptyClick", "Footstep", "ZombieGrowl", "ZombieDeath", "ZombieHit", "PlayerHurt",
            "Explosion", "Impact", "BarricadePlace"}

def reverb(dry, amount, **kw):
    kw["decay"] = max(kw.get("decay", 3.0), 6.0)                 # cauda curta: o som "se espalha" em vez de ecoar
    kw["length"] = min(kw.get("length", 1.8), 1.0)
    wet = conv(dry, forest_ir(**kw))
    out = np.zeros(len(wet)); out[: len(dry)] += dry
    return out + wet * amount * OPEN_AIR

def finish(x, peak=0.95, fade=0.03):
    """Corta silencio do fim, fade-out curto e normaliza o pico."""
    thr = np.max(np.abs(x)) * 10 ** (-58 / 20)
    idx = np.nonzero(np.abs(x) > thr)[0]
    x = x[: (idx[-1] + 1) if len(idx) else len(x)]
    nf = min(len(x), int(fade * SR))
    x[-nf:] *= np.linspace(1, 0, nf)
    return x / (np.max(np.abs(x)) + 1e-9) * peak

def write(name, x):
    os.makedirs(OUT, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())

# ===================================================================================== armas
def gunshot(body_lp, body_decay, sub=(140, 48, 30), crack=0.8, mech=0.25, drive=2.2, verb=0.55, ir=None, var=1.0):
    t = T(0.45)
    cr = hp(noise(len(t)), 2200) * np.exp(-t * 550) * crack * 1.3                    # onda de choque (estalo seco)
    body = lp(noise(len(t)), sweep(t, body_lp * var * 1.3, 1400, 18)) * ramp(t, 0.0004) * np.exp(-t * body_decay)  # sem "abafar" no fim
    s0, s1, sk = sub
    thump = osc(sweep(t, s0 * var, s1, sk)) * np.exp(-t * sk * 0.55) * ramp(t, 0.002)   # pressao grave no peito
    mtx, _ = at(t, 0.003)
    mec = modes(mtx, np.array([2900, 4370, 6150, 7900]) * rng.uniform(0.93, 1.07),
                [160, 220, 260, 300], [0.5, 0.35, 0.25, 0.15]) * (t >= 0.003) * mech  # ferrolho/mecanismo
    dry = sat(cr + body * 1.2 + thump * 0.95 + mec, drive)
    return finish(reverb(dry, verb, **(ir or {})))

WEAPONS = {
    "ShootPistol":  dict(body_lp=5200, body_decay=34, sub=(150, 55, 32), crack=0.85, mech=0.3,  drive=2.0, verb=0.5,
                         ir=dict(length=1.5, decay=3.4)),
    "ShootSMG":     dict(body_lp=4600, body_decay=48, sub=(170, 65, 45), crack=0.7,  mech=0.35, drive=2.4, verb=0.32,
                         ir=dict(length=0.9, decay=5.0, echoes=((0.15, 0.2), (0.33, 0.1)))),
    "ShootShotgun": dict(body_lp=3600, body_decay=14, sub=(110, 38, 18), crack=0.6,  mech=0.2,  drive=3.0, verb=0.65,
                         ir=dict(length=2.2, decay=2.4)),
    "ShootRifle":   dict(body_lp=6500, body_decay=26, sub=(130, 45, 26), crack=1.1,  mech=0.3,  drive=2.6, verb=0.6,
                         ir=dict(length=2.0, decay=2.7, echoes=((0.19, 0.36), (0.42, 0.22), (0.8, 0.12)))),
}

def reload_sfx():
    """Recarga de carregador: soltar -> deslizar -> encaixar (tranco) -> puxar e soltar o ferrolho."""
    t = T(1.25); y = np.zeros(len(t)); j = lambda: rng.uniform(-0.02, 0.02)
    click = lambda f, a, d=260: modes(T(0.08), [f, f * 1.47, f * 2.13], [d, d * 1.3, d * 1.6], [a, a * 0.6, a * 0.35])
    def scrape(dur, f, a):
        tt = T(dur); return bp(noise(len(tt)), f, 1.5) * np.sin(np.pi * tt / dur) ** 0.7 * a
    place(y, click(3400, 0.5), 0.0 + j())                                      # botao do carregador
    place(y, scrape(0.13, 3000, 0.35), 0.06 + j())                              # carregador saindo
    tt = T(0.2)
    insert = osc(sweep(tt, 220, 120, 30)) * np.exp(-tt * 40) * 0.7 + lp(noise(len(tt)), 900) * np.exp(-tt * 50) * 0.6
    place(y, scrape(0.09, 2400, 0.3), 0.36 + j())
    place(y, insert, 0.46 + j()); place(y, click(1900, 0.9, 200), 0.46)        # encaixe com tranco metalico
    place(y, scrape(0.07, 4200, 0.3), 0.8 + j()); place(y, click(2700, 0.5), 0.8)   # puxa o ferrolho
    tt = T(0.35)
    slam = click(2300, 1.0, 120)
    place(y, slam, 0.95 + j())
    place(y, modes(tt, [5200, 7400], [18, 25], [0.06, 0.04]), 0.95)            # mola vibrando
    return finish(reverb(sat(y, 1.5), 0.12, length=0.6, decay=7.0, echoes=()))

# ---- recarga segmentada (sincronizada com a animacao do PlayerWeaponRig) ----
def _click(f, a, d=260, dur=0.08):
    return modes(T(dur), [f, f * 1.47, f * 2.13], [d, d * 1.3, d * 1.6], [a, a * 0.6, a * 0.35])

def _scrape(dur, f, a):
    tt = T(dur); return bp(noise(len(tt)), f, 1.5) * np.sin(np.pi * tt / dur) ** 0.7 * a

def _dry(y, drive=1.5): return finish(reverb(sat(y, drive), 0.05, length=0.4, decay=9.0, echoes=()))

def mag_out():
    y = np.zeros(int(0.32 * SR))
    place(y, _click(rng.uniform(3200, 3700), 0.6), 0.0)                       # botao do carregador
    place(y, _scrape(0.14, rng.uniform(2700, 3300), 0.45), 0.03)               # pente deslizando para fora
    place(y, _click(1600, 0.25, 160), 0.17)
    return _dry(y)

def mag_in():
    y = np.zeros(int(0.3 * SR)); tt = T(0.2)
    place(y, _scrape(0.06, 2400, 0.3), 0.0)
    insert = osc(sweep(tt, 230, 120, 30)) * np.exp(-tt * 40) * 0.7 + lp(noise(len(tt)), 1200) * np.exp(-tt * 50) * 0.6
    place(y, insert, 0.05); place(y, _click(rng.uniform(1800, 2100), 1.0, 200), 0.05)   # tranco metalico do encaixe
    return _dry(y, 1.8)

def bolt_rack():
    y = np.zeros(int(0.42 * SR))
    place(y, _click(2700, 0.5), 0.0); place(y, _scrape(0.08, 4200, 0.35), 0.0)   # puxa
    place(y, _click(rng.uniform(2200, 2500), 1.0, 120, 0.2), 0.13)              # solta: ferrolho batendo
    place(y, modes(T(0.25), [5200, 7400], [18, 25], [0.06, 0.04]), 0.13)        # mola
    return _dry(y, 1.8)

def shell_insert():
    y = np.zeros(int(0.18 * SR))
    place(y, _scrape(0.05, rng.uniform(1800, 2400), 0.4), 0.0)                  # cartucho entrando no tubo
    place(y, _click(rng.uniform(1300, 1600), 0.7, 220), 0.045)                  # mola do transportador
    place(y, modes(T(0.06), [900], [70], [0.25]), 0.045)                        # corpo plastico do cartucho
    return _dry(y, 1.4)

def pump_action():
    y = np.zeros(int(0.45 * SR))
    place(y, _scrape(0.09, 1800, 0.45), 0.0); place(y, _click(1500, 0.9, 140), 0.09)    # telha para tras
    place(y, _scrape(0.08, 2100, 0.45), 0.16); place(y, _click(1900, 1.0, 120), 0.24)   # para frente: trava
    place(y, osc(sweep(T(0.12), 180, 110, 25)) * np.exp(-T(0.12) * 35) * 0.5, 0.24)
    return _dry(y, 2.0)

def empty_click():
    t = T(0.12)
    y = modes(t, [3300, 5100, 6800], [320, 420, 500], [0.8, 0.5, 0.3]) + hp(noise(len(t)), 3000) * np.exp(-t * 600) * 0.4
    return finish(y, peak=0.8)

# ===================================================================================== passos (vegetacao)
def footstep(twig=False):
    t = T(0.38)
    thud = osc(sweep(t, 85, 45, 20)) * np.exp(-t * 28) * 0.9 + lp(noise(len(t)), 260) * np.exp(-t * 32) * 1.2  # peso no chao
    grains = np.zeros(len(t))
    for _ in range(rng.integers(26, 42)):                      # folhas/capim sendo esmagados (granular)
        g0 = abs(rng.normal(0.035, 0.04))
        n = int(rng.uniform(0.002, 0.007) * SR)
        place(grains, noise(n) * np.hanning(n) * rng.uniform(0.2, 1.0) * math.exp(-g0 * 14), g0)
    crunch = bp(grains, rng.uniform(2600, 4200), 0.9) * 0.9
    rustle = hp(noise(len(t)), 1800) * ramp(t, 0.012) * np.exp(-t * 14) * 0.18
    y = thud + crunch + rustle
    if twig:                                                    # graveto quebrando
        tt = T(0.06)
        place(y, modes(tt, [1250, 2100, 3300], [90, 140, 180], [0.6, 0.4, 0.3]) + hp(noise(len(tt)), 2000) * np.exp(-tt * 200) * 0.6,
              rng.uniform(0.01, 0.03))
    return finish(reverb(sat(y, 1.3), 0.08, length=0.5, decay=8.0, echoes=()))

# ===================================================================================== zumbis / player
def voice(dur, f0, f1, formants, rough=0.5, breath=0.25, drive=3.0, attack=0.08, release=0.3, gurgle=0.0, verb=0.15):
    """Voz rouca: trem glotal (dente de serra) com jitter e sub-harmonico (voz de fry) -> filtros de formante."""
    t = T(dur); n = len(t); k = t / dur
    jitter = lp(noise(n), 20.0) * 300                                                   # instabilidade da laringe
    f = (f0 + (f1 - f0) * k) * (1 + 0.04 * np.sin(2 * np.pi * 5.5 * t)) + jitter
    src = osc(f, "saw") + osc(f * 0.5, "saw") * rough                                 # sub-harmonico = rosnado
    src = src * (0.7 + 0.3 * np.abs(osc(f * 0.5)))                                   # pulsos irregulares
    src += noise(n) * breath
    y = np.zeros(n)
    for (fa, fb), q, g in formants:
        y += bp(src, fa + (fb - fa) * k, q) * g
    env = ramp(t, attack) * np.clip((dur - t) / release, 0, 1)
    env *= 0.75 + 0.25 * lp(noise(n), 12.0) * 6                                      # tremor de amplitude
    if gurgle > 0:
        y *= 1 - gurgle + gurgle * np.clip(lp(noise(n), 22.0) * 20 + 0.5, 0, 1)        # gorgolejo (sangue)
    y = sat(y * env, drive)
    return finish(reverb(y, verb, length=0.9, decay=4.5, echoes=((0.2, 0.15),)))

def growl(i):
    base = rng.uniform(62, 95)
    vow = [  # formantes "uhh" -> "aahh" (abrindo a mandibula)
        (((420, 650), 4.0, 1.0), ((900, 1150), 5.0, 0.7), ((2300, 2500), 6.0, 0.35), ((3400, 3300), 7.0, 0.15)),
        (((600, 380), 4.0, 1.0), ((1100, 850), 5.0, 0.7), ((2500, 2200), 6.0, 0.3), ((3300, 3500), 7.0, 0.12)),
        (((500, 700), 3.5, 1.0), ((1000, 1250), 4.5, 0.6), ((2400, 2600), 6.0, 0.4), ((3500, 3600), 7.0, 0.18)),
    ][i % 3]
    return voice(rng.uniform(1.0, 1.7), base, base * rng.uniform(0.8, 1.15), vow, rough=rng.uniform(0.5, 0.9),
                 breath=0.3, drive=3.5, attack=rng.uniform(0.06, 0.2), release=0.4)

def zombie_death(i):
    base = rng.uniform(95, 125)
    return voice(rng.uniform(1.1, 1.5), base, base * 0.42,
                 (((700, 350), 4.0, 1.0), ((1200, 800), 5.0, 0.6), ((2500, 2100), 6.0, 0.3)),
                 rough=0.9, breath=0.45, drive=3.0, attack=0.03, release=0.6, gurgle=0.6, verb=0.2)

def player_hurt(i):
    base = rng.uniform(120, 150)
    return voice(rng.uniform(0.24, 0.34), base, base * 0.78,
                 (((640, 520), 5.0, 1.0), ((1150, 980), 6.0, 0.55), ((2450, 2350), 7.0, 0.25)),
                 rough=0.25, breath=0.35, drive=2.2, attack=0.012, release=0.14, verb=0.06)

def zombie_hit():
    t = T(0.3)
    thump = osc(sweep(t, 140, 60, 25)) * np.exp(-t * 35) + lp(noise(len(t)), 500) * np.exp(-t * 40) * 0.9
    squelch = bp(noise(len(t)), sweep(t, rng.uniform(1600, 2400), 350, 18), 3.0) * np.exp(-t * 16) * 1.4  # carne molhada
    crunch = hp(noise(len(t)), 2500) * np.exp(-t * 120) * 0.35
    return finish(reverb(sat(thump + squelch + crunch, 2.0), 0.08, length=0.5, decay=8.0, echoes=()))

def impact():
    """Bala no chao/madeira: estalo + baque surdo + terra espirrando."""
    t = T(0.22)
    cr = hp(noise(len(t)), 3000) * np.exp(-t * 400) * 0.7
    thud = osc(sweep(t, 300, 150, 40)) * np.exp(-t * 60) * 0.6
    dirt = lp(noise(len(t)), rng.uniform(1200, 2200)) * ramp(t, 0.004) * np.exp(-t * 26) * 0.8
    return finish(reverb(cr + thud + dirt, 0.12, length=0.6, decay=6.0, echoes=()))

def explosion(i):
    t = T(2.2)
    boom = osc(sweep(t, 70, 26, 3)) * np.exp(-t * 2.6) * ramp(t, 0.004) * 1.2          # sub-grave
    roar = lp(noise(len(t)), sweep(t, 6000, 260, 3.2)) * np.exp(-t * 2.2) * ramp(t, 0.002) * 1.5
    crackle = np.zeros(len(t))
    for _ in range(140):                                                                # fogo/estilhacos
        s = rng.uniform(0.05, 1.6); n = int(rng.uniform(0.002, 0.01) * SR)
        place(crackle, noise(n) * np.hanning(n) * rng.uniform(0.2, 1.0) * math.exp(-s * 2.0), s)
    debris = np.zeros(len(t))
    for _ in range(12):                                                                 # pedacos caindo
        s = rng.uniform(0.5, 1.8); tt = T(0.1)
        place(debris, modes(tt, [rng.uniform(600, 2400)], [60], [0.25 * math.exp(-(s - 0.5))]), s)
    y = sat(boom + roar + hp(crackle, 1500) * 0.5 + debris, 3.2)
    return finish(reverb(y, 0.7, length=2.8, decay=1.8, echoes=((0.25, 0.4), (0.55, 0.25), (1.0, 0.12)), seed=i))

def barricade():
    t = T(0.6)
    wood = modes(t, np.array([170, 395, 760, 1240]) * rng.uniform(0.9, 1.1), [22, 30, 45, 60], [1.0, 0.6, 0.35, 0.2])
    knock = lp(noise(len(t)), 900) * np.exp(-t * 35) * 0.8
    rattle = np.zeros(len(t))
    for s in (0.09, 0.15, 0.22):                                                       # tabuas assentando
        tt = T(0.1); place(rattle, modes(tt, [rng.uniform(300, 600)], [50], [0.35]), s + rng.uniform(-0.02, 0.02))
    return finish(reverb(sat(wood + knock + rattle, 1.6), 0.15, length=0.8, decay=5.0, echoes=((0.17, 0.15),)))

# ===================================================================================== feedback de acerto (UI)
def hit_marker():
    """Tique seco e agudo de confirmacao (2D): curto para nao cansar com a SMG."""
    t = T(0.07)
    y = modes(t, [rng.uniform(2900, 3200), 4700, 6400], [180, 240, 320], [0.9, 0.45, 0.2])
    y += hp(noise(len(t)), 4000) * np.exp(-t * 900) * 0.5
    return finish(y, peak=0.85, fade=0.01)

def headshot():
    """Tiro na cabeca: estalo de osso + 'tink' metalico de recompensa + baque grave curto."""
    t = T(0.32)
    crack = hp(noise(len(t)), 1800) * np.exp(-t * 160) * 1.1
    bone = modes(t, [rng.uniform(820, 980), 1650, 2600], [55, 75, 110], [0.7, 0.4, 0.25])
    thump = osc(sweep(t, 120, 55, 30)) * np.exp(-t * 30) * 0.7
    ting = modes(t, [rng.uniform(3500, 3800), 5300], [16, 22], [0.22, 0.1])
    return finish(sat(crack + bone + thump, 1.8) + ting, peak=0.9)

# ===================================================================================== torres do modo Defesa
def tesla_zap():
    """Estalo eletrico: rajadas de ruido agudo picotado + zumbido de 120 Hz que cai."""
    t = T(0.35)
    gate = (np.sin(2*np.pi*rng.uniform(55, 75)*t) > 0.1).astype(float)
    crackle = hp(noise(len(t)), 2500) * gate * np.exp(-t * 9) * 1.2
    buzz = lp(osc(sweep(t, 240, 110, 8), "saw"), 1800) * np.exp(-t * 7) * 0.35
    zap = bp(noise(len(t)), sweep(t, 5200, 1200, 14), 4.0) * np.exp(-t * 12) * 1.4
    return finish(sat(crackle + zap + buzz, 2.5), peak=0.85)

def flame_burst():
    """Sopro de fogo: ruido grave filtrado com ataque suave + crepitar."""
    t = T(0.55)
    roar = lp(noise(len(t)), 900) * ramp(t, 0.06) * np.exp(-t * 3.2) * 1.4
    hiss = bp(noise(len(t)), 2400, 1.2) * ramp(t, 0.03) * np.exp(-t * 5) * 0.4
    crack = np.zeros(len(t))
    for _ in range(18):
        st = rng.uniform(0.02, 0.45); n = int(rng.uniform(0.002, 0.006) * SR)
        place(crack, noise(n) * np.hanning(n) * rng.uniform(0.2, 0.6), st)
    return finish(sat(roar + hiss + hp(crack, 2000), 1.6), peak=0.8, fade=0.08)

def mortar_launch():
    """Morteiro: 'tump' oco do tubo + sopro curto."""
    t = T(0.6)
    thump = osc(sweep(t, 160, 55, 30)) * np.exp(-t * 14) * 1.2
    tube = modes(t, [210, 420, 640], [18, 24, 30], [0.5, 0.25, 0.12])
    puff = lp(noise(len(t)), 1500) * np.exp(-t * 22) * 0.8
    return finish(reverb(sat(thump + tube + puff, 2.0), 0.25, length=0.9, decay=5.0, echoes=((0.2, 0.2),)), peak=0.9)

# ===================================================================================== veiculos (loops, tocados pelo VehicleController)
VEH_OUT = os.path.join(os.path.dirname(OUT), "Vehicles")

def engine_loop():
    """Ronco de V8 em marcha lenta, 1 s exato: so frequencias inteiras -> o loop emenda sem clique.
    A altura muda no jogo pelo pitch do AudioSource (rpm)."""
    t = T(1.0); y = np.zeros(len(t))
    for k in range(1, 28):                                   # harmonicos de 44 Hz com queda e fase fixa
        y += np.sin(2 * np.pi * 44 * k * t + rng.uniform(0, 6.28)) / (k ** 0.9)
    burble = 0.55 + 0.45 * np.sin(2 * np.pi * 22 * t) * np.sin(2 * np.pi * 11 * t + 1.3)   # pulsos irregulares do V8
    y *= burble
    y = lp(y, 1400) + 0.15 * hp(noise(len(t)), 3000) * (0.5 + 0.5 * np.sin(2 * np.pi * 44 * t))
    y = sat(y * 1.4, 2.2)
    return y / (np.max(np.abs(y)) + 1e-9) * 0.85                # sem fade: e loop

def tire_skid():
    """Chiado de pneu em loop (1 s, emenda por crossfade)."""
    n = int(1.2 * SR); t = np.arange(n) / SR
    squeal = np.sin(2 * np.pi * (880 + 25 * np.sin(2 * np.pi * 6 * t)) * t) * 0.35
    hiss = bp(noise(n), 1500, 1.5) * 0.9
    y = sat(squeal + hiss, 1.6)
    L, F = SR, int(0.2 * SR)
    out = y[:L].copy(); f = np.linspace(0, 1, F)
    out[:F] = y[:F] * f + y[L:L + F] * (1 - f)
    return out / (np.max(np.abs(out)) + 1e-9) * 0.8

def generate_vehicle_sfx():
    os.makedirs(VEH_OUT, exist_ok=True)
    for name, fn in (("EngineLoop", engine_loop), ("TireSkid", tire_skid)):
        x = fn(); pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
        with wave.open(os.path.join(VEH_OUT, name + ".wav"), "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
        print("ok", name)

# ===================================================================================== main
def generate(only=None):
    jobs = []
    for name, p in WEAPONS.items():
        for i in range(4): jobs.append((f"{name}_{i}", lambda p=p: gunshot(var=rng.uniform(0.94, 1.06), **p)))
    jobs += [(f"Reload_{i}", reload_sfx) for i in range(3)]
    jobs += [(f"EmptyClick_{i}", empty_click) for i in range(2)]
    if True:
        jobs += [(f"MagOut_{i}", mag_out) for i in range(3)]
        jobs += [(f"MagIn_{i}", mag_in) for i in range(3)]
        jobs += [(f"BoltRack_{i}", bolt_rack) for i in range(3)]
        jobs += [(f"ShellInsert_{i}", shell_insert) for i in range(4)]
        jobs += [(f"PumpAction_{i}", pump_action) for i in range(2)]
    jobs += [(f"Footstep_{i}", (lambda i=i: footstep(twig=i in (2, 5)))) for i in range(6)]
    jobs += [(f"ZombieGrowl_{i}", (lambda i=i: growl(i))) for i in range(5)]
    jobs += [(f"ZombieDeath_{i}", (lambda i=i: zombie_death(i))) for i in range(3)]
    jobs += [(f"ZombieHit_{i}", zombie_hit) for i in range(4)]
    jobs += [(f"PlayerHurt_{i}", (lambda i=i: player_hurt(i))) for i in range(3)]
    jobs += [(f"Impact_{i}", impact) for i in range(4)]
    jobs += [(f"Explosion_{i}", (lambda i=i: explosion(i))) for i in range(2)]
    jobs += [(f"BarricadePlace_{i}", barricade) for i in range(2)]
    jobs += [(f"HitMarker_{i}", hit_marker) for i in range(3)]
    jobs += [(f"Headshot_{i}", headshot) for i in range(3)]
    jobs += [(f"TeslaZap_{i}", tesla_zap) for i in range(3)]
    jobs += [(f"FlameBurst_{i}", flame_burst) for i in range(3)]
    jobs += [(f"MortarLaunch_{i}", mortar_launch) for i in range(3)]
    # Slots gravados (Freesound CC0, Tools/Audio/freesound_sfx.py) nao sao sobrescritos — so com SYNTH_ALL=True para comparar.
    jobs = [(n, f) for n, f in jobs if SYNTH_ALL or n.rsplit("_", 1)[0] not in RECORDED]
    if only: jobs = [(n, f) for n, f in jobs if n.rsplit("_", 1)[0] in only]   # ex.: generate(only=("HitMarker",))
    for name, fn in jobs:
        write(name, fn()); print("ok", name)
    return len(jobs)

if __name__ == "__main__":
    print(generate(), "arquivos em", OUT)
