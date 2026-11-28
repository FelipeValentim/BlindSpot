"""
Blindspot - COTAS da metralhadora leve "Martelo" (desenho proprio, sem base em arma real).
So dados (sem bpy): lido pelo bs_weapons.py e pelo esboco de conceito.
Convencao (igual as outras armas): cano para -Y (vira +Z na Unity), +Z para cima, +X = ESQUERDA da arma,
1 un = 1 m, origem logo acima do gatilho (linha de baixo da caixa da culatra).
Perfis = listas (y, z) no plano lateral, extrudados em X com a espessura indicada.
"""

BORE_Z = 0.075            # altura do eixo do cano
LEN_TOTAL = (-0.71, 0.485)  # boca do quebra-chamas -> soleira (1,195 m)

LMG = {
    # ---- corpo ----
    "receiver":   dict(pts=[(-0.165, 0.035), (-0.14, 0.0), (0.14, 0.0), (0.14, 0.115), (-0.125, 0.115), (-0.165, 0.098)],
                       w=0.068, mat="BS_GunDark"),                       # (E1) caixa da culatra: frente em cunha
    # E2: a caixa vira 2 volumes -> degrau horizontal na lateral (linha de desenho): parte de cima larga, alojamento do
    # gatilho mais estreito por baixo (sobreposicao de 3 mm, intencional).
    "receiver_up": dict(pts=[(-0.165, 0.045), (0.14, 0.045), (0.14, 0.115), (-0.125, 0.115), (-0.165, 0.098)], w=0.068, mat="BS_GunDark"),
    "receiver_lo": dict(pts=[(-0.157, 0.048), (-0.14, 0.012), (-0.128, 0.0), (0.14, 0.0), (0.14, 0.048)], w=0.056, mat="BS_GunDark"),
    "cover":      dict(pts=[(-0.125, 0.115), (0.105, 0.115), (0.105, 0.148), (0.07, 0.156), (-0.10, 0.142), (-0.125, 0.128)],
                       w=0.062, mat="BS_GunMetal"),   # tampa: sobe para tras, dobradica na frente (EMPTIES["Cover_Hinge"])
    "rear_sight": dict(pts=[(0.07, 0.155), (0.098, 0.149), (0.098, 0.178), (0.078, 0.178)], w=0.03, mat="BS_GunDark"),
    "grip":       dict(pts=[(0.05, 0.0), (0.10, 0.0), (0.13, -0.115), (0.085, -0.125), (0.06, -0.05)], w=0.032, mat="BS_GunDark"),
    "guard":      dict(pts=[(-0.01, 0.0), (0.05, 0.0), (0.05, -0.012), (0.035, -0.035), (-0.01, -0.035)], w=0.012, mat="BS_GunDark"),
    "stock":      dict(pts=[(0.14, 0.108), (0.30, 0.096), (0.46, 0.088), (0.46, -0.07), (0.43, -0.076), (0.33, -0.04),
                            (0.24, -0.018), (0.14, 0.0)], w=0.046, mat="BS_Wood"),   # coronha de madeira, reta (recuo em linha)
    # E2: coronha como casca por SECOES (y, topo, base, meia-largura, chanfro): octogono chanfrado que afina na garganta
    # (pega da mao) e cresce ate a soleira; o chanfro maior embaixo vira a faceta que pega luz.
    # E2: coronha como casca por SECOES (y, topo, base, meia-largura, chanfro de cima, chanfro de baixo): garganta fina
    # atras da empunhadura, lombada de apoio do rosto (topo sobe um pouco no meio) e chanfro de baixo maior (faceta de luz).
    "stock_sec":  [(0.140, 0.108, 0.000, 0.021, 0.006, 0.006), (0.200, 0.103, -0.010, 0.017, 0.008, 0.009),
                   (0.265, 0.104, -0.026, 0.019, 0.010, 0.013), (0.335, 0.104, -0.043, 0.022, 0.011, 0.016),
                   (0.400, 0.100, -0.058, 0.023, 0.010, 0.016), (0.460, 0.095, -0.070, 0.024, 0.008, 0.012)],
    "butt":       dict(pts=[(0.46, 0.098), (0.485, 0.098), (0.485, -0.078), (0.46, -0.074)], w=0.05, mat="BS_GunDark"),
    "handguard":  dict(pts=[(-0.38, 0.046), (-0.165, 0.046), (-0.172, 0.006), (-0.20, -0.012), (-0.355, -0.012), (-0.38, 0.012)],
                       w=0.058, mat="BS_Wood"),                          # guarda-mao de madeira sob a camisa (mao de apoio)
    # ---- cano ----
    "shroud":     dict(y=(-0.165, -0.48), r=0.034, sides=6, mat="BS_GunMetal"),   # camisa de refrigeracao SEXTAVADA
    "slots":      dict(y0=-0.20, n=5, step=0.056, len=0.04, h=0.012),            # janelas da camisa (fundo escuro)
    "barrel":     dict(y=(-0.47, -0.65), r=0.012, mat="BS_GunDark"),   # comeca DENTRO da camisa (E5: tampa coplanar)
    "hider":      dict(y=(-0.645, -0.71), r=0.019, mat="BS_GunMetal"),           # quebra-chamas com 4 fendas
    "front_sight": dict(y=-0.60, top=0.128, mat="BS_GunDark"),
    # alca de transporte. E6: na mira em 1a pessoa a alca central tapava a massa de mira -> deslocada 4 cm para a ESQUERDA
    # (pernas saem da face de cima-esquerda da camisa e inclinam para fora) e mais baixa.
    "handle":     dict(y=(-0.2525, -0.3925), top=0.15,   # pernas nas faixas SOLIDAS entre as janelas (E6)
                        x_base=0.024, x_top=0.05,  mat="BS_GunDark", grip_mat="BS_Wood"),
    "bipod":      dict(y=(-0.47, -0.39), z=0.034, spread=0.024, mat="BS_GunMetal"),         # bipe dobrado
    # ---- pecas moveis ----
    "box":        dict(y=(-0.135, -0.015), z=(-0.14, -0.004), w=0.078, x=0.012, mat="BS_Camo1"),   # caixa de 100 tiros (Mag)
    "belt":       dict(n=6, mat="BS_Brass", link_mat="BS_GunDark"),                               # fita: caixa -> janela esq.
    "charger":    dict(pos=(0.042, 0.03, 0.07), mat="BS_GunMetal"),                                # alavanca de manejo (esq., atras da fita)
}

# ---- E3: detalhes de forma (recessos de verdade = faces afundadas com paredes, nao adesivos) ----
DETAIL = {
    # janelas da camisa: nas 2 faces de cima-lado do sextavado (normal a 30 graus), recuo de 8 mm
    "shroud_slots": dict(y=[(-0.19, -0.245), (-0.26, -0.315), (-0.33, -0.385), (-0.40, -0.455)], margin=0.007, depth=0.008),
    # quebra-chamas octogonal: 4 fendas nas faces diagonais, perto da boca
    "hider_slots":  dict(y=(-0.705, -0.66), margin=0.0035, depth=0.006, r=0.019),
    # caixa da culatra (parte de cima): janela de ejecao (direita), boca da fita (esquerda) e sulco de alivio (2 lados)
    "port":         dict(n=(-1, 0, 0), y=(-0.075, -0.005), z=(0.055, 0.09), depth=0.006),
    "feed":         dict(n=(1, 0, 0), y=(-0.105, -0.04), z=(0.075, 0.105), depth=0.010),
    "groove":       dict(y=(0.02, 0.12), z=(0.072, 0.09), depth=0.003),
    # fita: curva de Bezier no plano X-Z (lado esquerdo) da boca da caixa ate a boca da fita; cartuchos deitados ao longo de Y
    # (E5: p2 em x 0,044 -> o ultimo cartucho fica rente a boca, FORA da parede: a caixa desce sem a fita raspar)
    "belt_path":    dict(p0=(0.034, 0.0), c=(0.088, 0.04), p2=(0.044, 0.090), n=11, r=0.0055,
                         case_y=(-0.045, -0.105), tip_y=-0.122, clip_y=-0.075, tip_mat="BS_Lips"),
    # (E5: o rebite de cima da frente estava dentro da boca da fita, flutuando -> y -0,135)
    "rivets":       [(0.0345, -0.135, 0.10), (0.0345, 0.11, 0.10), (0.0285, -0.11, 0.024), (0.0285, 0.12, 0.024)],
}

EMPTIES = {
    "Muzzle": (0.0, -0.71, BORE_Z),
    "Grip_R": (0.0, 0.085, -0.04),
    "Grip_L": (-0.005, -0.25, -0.027),     # palma 1,5 cm ABAIXO do guarda-mao (fundo z -0,012): com -0,005 a mao entrava 2,4 cm (HandPenetration)
    "Bolt":   (0.05, 0.03, 0.07),
    "Port":   (-0.036, -0.04, 0.072),      # janela de ejecao na DIREITA (E3)
    "Cover_Hinge": (0.0, -0.125, 0.115),   # E5: na QUINA de baixo da frente da tampa (acima dela a tampa entrava na caixa)
}

PALETA = [  # (material, uso) - todas ja existem no Palette do builder
    ("BS_GunDark", "caixa da culatra, cano, empunhadura, soleira, alca"),
    ("BS_GunMetal", "tampa, camisa sextavada, quebra-chamas, bipe, alavanca"),
    ("BS_Wood", "coronha, guarda-mao, punho da alca"),
    ("BS_Camo1", "caixa de municao (verde-oliva, combina com o Lobo)"),
    ("BS_Brass", "cartuchos da fita (acento)"),
    ("BS_Lips", "ponta de cobre dos cartuchos (E3; mesma da cartucheira do Lobo)"),
]
