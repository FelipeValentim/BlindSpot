"""
Blindspot - SFX gravados (CC0, Freesound) -> Assets/_Blindspot/Audio/SFX/<Slot>_<n>.wav + Assets/_Blindspot/Audio/CREDITS.md
Precisa do Blender (modulo aud decodifica OGG). A chave da API fica em %USERPROFILE%\\.freesound_key
(ver D:/GameDev/CREDENCIAIS_API.md).
Uso (Blender > Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Audio/freesound_sfx.py", encoding="utf-8").read()); build_sfx()
    build_sfx(only=("ShootRifle",))   # refaz so alguns slots
    build_ambience()                  # fundos em loop (Audio/Ambience/Amb_*.wav, estereo)
Sem interface (o MCP do Blender as vezes trava em rede):
    blender.exe -b --factory-startup -setaudio None --python-expr "exec(open(r'<este arquivo>', encoding='utf-8').read()); print(build_ambience())"
Cada gravacao e cortada em "eventos" (energia acima de 7% do pico; silencios menores que `gap` nao separam o evento),
com pre-roll de 6 ms, cauda limitada a `maxlen`, fades e pico normalizado em 0,9. Gravacoes com varias tomadas viram
variacoes (ate 3 por arquivo). Slots que nao estao em PICK continuam sintetizados por bs_sfx.py (UI: WaveStart etc.).
Trocar um som: mude o id em PICK (busque em freesound.org com filtro de licenca CC0) e rode de novo.
"""
import aud, json, os, tempfile, urllib.request, wave
import numpy as np

SR = 44100
ROOT = r"D:/GameDev/BlindSpot/BlindSpot"
OUT = ROOT + "/Assets/_Blindspot/Audio/SFX"
CREDITS = ROOT + "/Assets/_Blindspot/Audio/CREDITS.md"
CACHE = os.path.join(tempfile.gettempdir(), "blindspot_freesound")

# slot (prefixo do SoundId): ids do Freesound (todos CC0)
PICK = {
    "ShootPistol":    [163456, 427592, 344143, 344142],
    "ShootSMG":       [258198, 258257, 579531, 855654],
    "ShootShotgun":   [473846, 405504, 408099, 564480],
    "ShootRifle":     [427596, 855842, 855843, 432366],
    "ShootLMG":       [212601, 212607, 122103, 865994],   # metralhadora "Martelo": estampido mais grave e encorpado
    "MagOut":         [104407, 323369],
    "MagIn":          [379977, 171209],
    "BoltRack":       [107793, 204204, 442560],
    "ShellInsert":    [108793, 500293],
    "PumpAction":     [449614, 449612, 449613, 351226],
    "EmptyClick":     [674568, 725402],
    "Footstep":       [151230, 151228, 151235, 151229, 421128],
    "FootstepSnow":   [384424],
    "ZombieGrowl":    [555414, 77635, 77632, 171178],
    "ZombieDeath":    [163440, 163439, 555412, 555411, 163445],
    "ZombieHit":      [522091, 530117, 779805, 555420],
    "PlayerHurt":     [464486, 547203, 547192, 547205, 547206],
    "Explosion":      [482992, 587886, 446625],
    "Impact":         [394182, 392975],
    "BarricadePlace": [449955, 723568, 577455],
    "ShellDrop":        [773857, 773855, 773854, 773859, 773858],   # MrGungus: .357, 5.56, 7.62x39, .223, .22lr
    "ShellDropShotgun": [773860],
    "AmbCrow":          [75162, 741366, 536732],                     # tocados longe (passa-baixa) pelo AmbientAudio
    "AmbWolf":          [398430, 378334],
}
# gap = silencio maximo dentro de um mesmo evento (s); maxlen = corte duro (s)
RULES = {
    "ShootPistol": (0.25, 1.2), "ShootSMG": (0.12, 0.6), "ShootShotgun": (0.3, 1.6), "ShootRifle": (0.25, 1.4), "ShootLMG": (0.22, 1.3),
    "MagOut": (0.12, 0.9), "MagIn": (0.12, 0.8), "BoltRack": (0.3, 0.9), "ShellInsert": (0.1, 0.6), "PumpAction": (0.3, 0.8),
    "EmptyClick": (0.1, 0.4), "Footstep": (0.08, 0.5), "FootstepSnow": (0.08, 0.6),
    "ZombieGrowl": (0.3, 3.5), "ZombieDeath": (0.3, 2.5), "ZombieHit": (0.1, 0.7), "PlayerHurt": (0.15, 0.7),
    "Explosion": (0.5, 4.0), "Impact": (0.15, 0.8), "BarricadePlace": (0.15, 1.2),
    "ShellDrop": (0.3, 1.4), "ShellDropShotgun": (0.3, 1.4), "AmbCrow": (0.35, 4.0), "AmbWolf": (0.6, 9.0),
}
# sons de ambiente "distantes": passa-baixa (Hz) — o agudo se perde com a distancia
DISTANT = {"AmbCrow": 3000, "AmbWolf": 2000}

# fundos em loop: candidatos (ids CC0) -> escolhe o trecho mais ESTAVEL (sem evento que chame atencao a cada repeticao)
AMBIENCE_OUT = ROOT + "/Assets/_Blindspot/Audio/Ambience"
AMBIENCE = {
    "Amb_Forest": ([563571, 636425, 670307, 201897], 60),
    "Amb_Snow":   ([505999, 675701, 22606], 60),
}
MAX_PER_SLOT = 8

def _key():
    return open(os.path.expanduser("~/.freesound_key"), encoding="utf-8").read().strip()

def _fetch(url, path, timeout=90):
    """Baixa com timeout para um .part e so entao renomeia: download travado nunca deixa arquivo vazio no cache."""
    if os.path.exists(path) and os.path.getsize(path) > 0: return
    data = urllib.request.urlopen(url, timeout=timeout).read()
    open(path + ".part", "wb").write(data)
    os.replace(path + ".part", path)

def _info(sound_id, key):
    url = f"https://freesound.org/apiv2/sounds/{sound_id}/?fields=id,name,username,url,license,previews&token={key}"
    return json.load(urllib.request.urlopen(url, timeout=40))

def _load(path):
    x = aud.Sound(path).resample(SR, False).data()
    return (x.mean(axis=1) if x.ndim == 2 else x).astype(np.float64)

def _events(x, gap, maxlen):
    win = int(0.01 * SR)
    env = np.sqrt(np.convolve(x * x, np.ones(win) / win, mode="same"))
    on = env > env.max() * 0.07
    regs, i, n = [], 0, len(x)
    while i < n:
        if not on[i]: i += 1; continue
        j = i
        while j < n:
            if on[j]: j += 1; continue
            k = j
            while k < n and not on[k] and k - j < gap * SR: k += 1
            if k < n and on[k] and k - j < gap * SR: j = k; continue
            break
        regs.append((i, j)); i = j
    peak = np.abs(x).max()
    clips = []
    for a, b in [(a, b) for a, b in regs if np.abs(x[a:b]).max() >= 0.35 * peak and b - a > 0.03 * SR][:3]:
        a = max(0, a - int(0.006 * SR)); b = min(n, b + int(0.12 * SR), a + int(maxlen * SR))
        c = x[a:b].copy()
        fi, fo = int(0.004 * SR), min(len(c) // 3, int(0.04 * SR))
        c[:fi] *= np.linspace(0, 1, fi); c[-fo:] *= np.linspace(1, 0, fo)
        c -= c.mean()
        clips.append(c / (np.abs(c).max() + 1e-9) * 0.9)
    return clips

SHOT_MIN = {"ShootPistol": 0.16, "ShootSMG": 0.12, "ShootShotgun": 0.4, "ShootRifle": 0.16, "ShootLMG": 0.3}   # Martelo: guarda a cauda grave (0,16 s soava seco)

def _single_shot(c, slot):
    """Tiros: gravacoes as vezes trazem rajada (3+ disparos ~65 ms). So nesse caso corta antes do 2o disparo
    (respeitando uma duracao minima por arma — 2 ataques costumam ser o proprio estampido + eco/mecanismo)."""
    win = int(0.004 * SR)
    env = np.sqrt(np.convolve(c * c, np.ones(win) / win, mode="same"))
    thr = env.max() * 0.45
    attacks, last = [], -1
    for i in range(1, len(env)):
        if env[i] >= thr and env[i - 1] < thr and (last < 0 or i - last > 0.05 * SR):
            attacks.append(i); last = i
    # 2 ataques: no fuzil/pistola, um 2o ataque >85 ms depois é outro disparo (cadência de AK ~100 ms), não eco
    double = len(attacks) == 2 and slot in ("ShootRifle", "ShootPistol") and attacks[1] - attacks[0] > 0.085 * SR
    if len(attacks) < 3 and not double: return c
    cut = max(attacks[1] - int(0.004 * SR), int(SHOT_MIN.get(slot, 0.15) * SR))
    if cut >= len(c): return c
    c = c[:cut].copy()
    fo = min(len(c) // 3, int(0.03 * SR))
    c[-fo:] *= np.linspace(1, 0, fo)
    return c / (np.abs(c).max() + 1e-9) * 0.9

def _write(path, c):
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(c, -1, 1) * 32767).astype("<i2").tobytes())

def _is_cc0(info):
    lic = info.get("license", "")
    return "Creative Commons 0" in lic or "publicdomain/zero" in lic

def build_sfx(only=None):
    key = _key(); os.makedirs(CACHE, exist_ok=True)
    report, credits = {}, _read_credits()
    for slot, ids in PICK.items():
        if only and slot not in only: continue
        for f in os.listdir(OUT):
            if f.startswith(slot + "_") and (f.endswith(".wav") or f.endswith(".wav.meta")): os.remove(os.path.join(OUT, f))
        credits = [c for c in credits if c[0] != slot]
        idx = 0
        for sid in ids:
            if idx >= MAX_PER_SLOT: break
            info = _info(sid, key)
            if not _is_cc0(info):
                print("pulando (licenca nao CC0):", sid); continue
            path = os.path.join(CACHE, f"{sid}.ogg")
            _fetch(info["previews"]["preview-hq-ogg"], path)
            for c in _events(_load(path), *RULES[slot]):
                if idx >= MAX_PER_SLOT: break
                if slot.startswith("Shoot"): c = _single_shot(c, slot)
                if slot in DISTANT: c = _lowpass(c, DISTANT[slot])
                _write(f"{OUT}/{slot}_{idx}.wav", c)
                report.setdefault(slot, []).append(f"{idx}:{len(c)/SR:.2f}s<-{sid}")
                idx += 1
            credits.append((slot, info["name"], info["username"], info["url"]))
    _write_credits(credits)
    return report

def _lowpass(c, fc):
    """Passa-baixa suave (~12 dB/oct) no dominio da frequencia."""
    X = np.fft.rfft(c); f = np.fft.rfftfreq(len(c), 1.0 / SR)
    y = np.fft.irfft(X / np.sqrt(1.0 + (f / fc) ** 4), len(c))
    return y / (np.abs(y).max() + 1e-9) * 0.9

def _load_stereo(path):
    x = aud.Sound(path).resample(SR, False).data()
    if x.ndim == 1: x = np.stack([x, x], 1)
    return x[:, :2].astype(np.float64)

def _steadiest(x, seconds, xfade):
    """Janela com a menor variacao de volume (dB a cada 1 s) + penalidade pelo maior salto entre segundos."""
    mono = x.mean(1); n = len(mono) // SR
    db = np.array([10 * np.log10(np.mean(mono[i * SR:(i + 1) * SR] ** 2) + 1e-12) for i in range(n)])
    w = int(seconds + xfade + 1)
    if n < w: return None
    def score(i): seg = db[i:i + w]; return float(np.std(seg) + 0.15 * np.max(np.abs(np.diff(seg))))
    best = min(range(0, n - w + 1), key=score)
    seg = db[best:best + w]
    return best, score(best), float(seg.max() - seg.min())

def _loop(x, start_s, seconds, xfade):
    """Loop sem emenda: o fim continua no inicio (crossfade de potencia constante), RMS em -20 dBFS."""
    a, L, F = int(start_s * SR), int(seconds * SR), int(xfade * SR)
    seg = x[a:a + L + F].copy()
    t = np.linspace(0.0, np.pi / 2, F)[:, None]
    seg[:F] = seg[:F] * np.sin(t) + seg[L:L + F] * np.cos(t)
    out = seg[:L] - seg[:L].mean(0)
    out *= 10 ** (-20 / 20) / (np.sqrt(np.mean(out ** 2)) + 1e-12)
    pk = np.abs(out).max()
    return out * (0.95 / pk) if pk > 0.95 else out

def _write_stereo(path, x):
    with wave.open(path, "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())

def build_ambience(only=None, xfade=4.0):
    key = _key(); os.makedirs(CACHE, exist_ok=True); os.makedirs(AMBIENCE_OUT, exist_ok=True)
    report, credits = {}, _read_credits()
    for name, (ids, seconds) in AMBIENCE.items():
        if only and name not in only: continue
        cands = []
        for sid in ids:
            info = _info(sid, key)
            if not _is_cc0(info): print("pulando (licenca nao CC0):", sid); continue
            path = os.path.join(CACHE, f"{sid}.ogg")
            _fetch(info["previews"]["preview-hq-ogg"], path)
            x = _load_stereo(path)
            st = _steadiest(x, seconds, xfade)
            if st is None: continue
            cands.append((st[1], sid, info, x, st))
            report.setdefault(name, []).append(f"{sid}: score {st[1]:.2f} (faixa {st[2]:.1f} dB, inicio {st[0]} s)")
        if not cands: continue
        _, sid, info, x, st = min(cands, key=lambda c: c[0])
        _write_stereo(f"{AMBIENCE_OUT}/{name}.wav", _loop(x, st[0], seconds, xfade))
        report[name].append(f"ESCOLHIDO {sid} ({info['name']})")
        credits = [c for c in credits if c[0] != name] + [(name, info["name"], info["username"], info["url"])]
    _write_credits(credits)
    return report

def _read_credits():
    if not os.path.exists(CREDITS): return []
    rows = []
    for line in open(CREDITS, encoding="utf-8"):
        parts = [p.strip() for p in line.strip().strip("|").split("|")]
        if len(parts) == 4 and parts[0] not in ("Slot (SoundId)", "---"): rows.append(tuple(parts))
    return rows

def _write_credits(credits):
    lines = ["# Créditos de áudio", "",
             "Sons gravados do Freesound, todos com licença **CC0 / domínio público** (crédito não obrigatório, listado por organização).",
             "Gerados por `Tools/Audio/freesound_sfx.py`. Os sons de UI (WaveStart, WeaponUnlock) são sintetizados por `Tools/Audio/bs_sfx.py`.", "",
             "| Slot (SoundId) | Som | Autor | Link |", "|---|---|---|---|"]
    for slot, name, user, url in sorted(credits, key=lambda c: (c[0], c[1])):
        lines.append(f"| {slot} | {name.replace('|', '/')} | {user} | {url} |")
    open(CREDITS, "w", encoding="utf-8").write("\n".join(lines) + "\n")
