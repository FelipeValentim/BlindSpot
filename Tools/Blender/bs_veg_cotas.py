"""
Blindspot - COTAS do cenário v2 (vegetação, pedras, madeira caída). Só dados (sem bpy): lido por bs_vegetation.py.
Super prompt low poly: E0 (28/11/2026). Substitui os pinheiros/arbustos/grama/pedras de bs_environment.py.
Convenção: frente = -Y, +Z para cima, 1 un = 1 m, PIVÔ NO CHÃO no centro do tronco/touceira (o vento do shader pesa
pela altura acima do pivô: o pivô no chão é obrigatório). Escala estilizada: árvores ~0,5-0,7 do real (player 1,8 m).

Estilo (critério de aprovação, ref. Never Be Alone / Synty): silhueta primeiro e legível de longe; facetas grandes e
limpas (nada de "bolha" nem ruído miúdo); 2-3 tons por elemento (sombra embaixo, médio, luz nas pontas); chanfro de 1
segmento em pedra e madeira; irregularidade controlada (variação por semente, nunca simétrico perfeito); cores da paleta BS_*.
"""

# ------------------------------------------------------------------ árvores de copa em camadas (pinheiro/abeto)
# tiers: n camadas; r0/r1 = raio da camada de baixo/de cima (m); lobes = galhos por camada (estrela facetada);
# droop = quanto a ponta do galho cai (m); bare = fração da altura com tronco nu; lean = inclinação (graus);
# skip = camadas faltando (árvore torta/maltratada); seed = variação.
PINES = {
    "BS_PineV2_A": dict(H=6.0,  tiers=5, r0=1.9, r1=0.45, lobes=7, droop=0.35, bare=0.16, trunk=0.20, lean=0,  skip=(),     seed=11),  # jovem
    "BS_PineV2_B": dict(H=9.5,  tiers=7, r0=2.6, r1=0.50, lobes=8, droop=0.45, bare=0.20, trunk=0.26, lean=0,  skip=(),     seed=12),  # médio
    "BS_PineV2_C": dict(H=13.0, tiers=8, r0=2.9, r1=0.55, lobes=8, droop=0.50, bare=0.30, trunk=0.32, lean=0,  skip=(2,),   seed=13),  # alto
    "BS_PineV2_D": dict(H=10.0, tiers=6, r0=2.4, r1=0.50, lobes=7, droop=0.55, bare=0.26, trunk=0.28, lean=7,  skip=(1, 4), seed=14),  # torto/vento
}
SPRUCES = {   # abeto: coluna estreita, muitas camadas pequenas
    "BS_SpruceV2_A": dict(H=7.0,  tiers=9,  r0=1.35, r1=0.30, lobes=6, droop=0.30, bare=0.10, trunk=0.18, lean=0, skip=(), seed=21),
    "BS_SpruceV2_B": dict(H=10.0, tiers=11, r0=1.6,  r1=0.30, lobes=6, droop=0.35, bare=0.12, trunk=0.22, lean=0, skip=(), seed=22),
    "BS_SpruceV2_C": dict(H=14.0, tiers=13, r0=1.9,  r1=0.32, lobes=7, droop=0.40, bare=0.14, trunk=0.26, lean=3, skip=(5,), seed=23),
}
DEAD = {      # árvore morta: tronco com tocos de galho; topo quebrado ou bifurcado
    "BS_DeadV2_A": dict(H=7.5, trunk=0.36, branches=7, top="broken", lean=4,  seed=31),   # tronco quebrado (snag)
    "BS_DeadV2_B": dict(H=9.0, trunk=0.38, branches=10, top="fork",   lean=0,  seed=32),   # bifurcada, galhos secos
    "BS_DeadV2_C": dict(H=6.5, trunk=0.40, branches=7, top="broken", lean=12, seed=33),   # inclinada, quase caindo
}

# ------------------------------------------------------------------ baixos
BUSHES = {
    "BS_BushV2_A": dict(kind="round",  R=0.9,  H=1.1, lobes=6, seed=41),   # folhoso redondo (tufos facetados)
    "BS_BushV2_B": dict(kind="spiky",  R=1.2,  H=0.8, lobes=9, seed=42),   # rasteiro espinhoso (tipo zimbro)
    "BS_BushV2_C": dict(kind="berry",  R=0.8,  H=1.0, lobes=5, seed=43),   # com frutinhas (acento BS_Flower)
}
GRASSES = {   # touceiras: lâminas facetadas (2 tris com dobra) em leque; flores/sementes como acento
    "BS_GrassV2_A": dict(blades=15,  H=0.45, spread=0.18, dry=0.15, flowers=0, seeds=0, seed=51),   # curta verde
    "BS_GrassV2_B": dict(blades=16, H=0.85, spread=0.22, dry=0.75, flowers=0, seeds=4, seed=52),   # alta seca (espigas)
    "BS_GrassV2_C": dict(blades=12,  H=0.50, spread=0.25, dry=0.25, flowers=4, seeds=0, seed=53),   # com flores
    "BS_GrassV2_D": dict(blades=22, H=0.65, spread=0.30, dry=0.45, flowers=0, seeds=0, seed=54),   # capim largo misto
}
FERNS = {     # samambaia: frondes em arco com folíolos em zigue-zague
    "BS_FernV2_A": dict(fronds=7, L=0.75, arch=0.35, seed=61),
    "BS_FernV2_B": dict(fronds=9, L=1.00, arch=0.45, seed=62),
    "BS_FernV2_C": dict(fronds=5, L=0.55, arch=0.25, seed=63),
}
ROCKS = {     # blocos chanfrados com facetas de estrato; musgo por cima nas maiores
    "BS_RockV2_A": dict(kind="cluster", size=(0.6, 0.5, 0.35), parts=3, moss=0.0, seed=71),   # pedrinhas em grupo
    "BS_RockV2_B": dict(kind="boulder", size=(1.3, 1.1, 0.9),  parts=1, moss=0.3, seed=72),   # pedra média
    "BS_RockV2_C": dict(kind="outcrop", size=(2.8, 2.0, 1.8),  parts=3, moss=0.5, seed=73),   # afloramento grande
    "BS_RockV2_D": dict(kind="slab",    size=(2.0, 1.4, 0.35), parts=1, moss=0.6, seed=74),   # laje baixa
}
WOOD = {      # madeira caída
    "BS_LogV2_A":    dict(kind="log",   L=4.5, R=0.32, seed=81),   # tronco caído com ponta quebrada e musgo
    "BS_StumpV2_A":  dict(kind="stump", L=0.7, R=0.42, seed=82),   # toco com raízes
    "BS_BranchV2_A": dict(kind="pile",  L=1.6, R=0.08, seed=83),   # pilha de galhos
}

# só no mapa de gelo (generate_vegetation(snow=True)): montes de neve e pedras com gelo
SNOW_ONLY = {
    "BS_SnowDriftV2_A": dict(kind="drift", size=(1.8, 1.2, 0.45), seed=91),
    "BS_SnowDriftV2_B": dict(kind="drift", size=(3.0, 1.6, 0.7),  seed=92),
    "BS_SnowDriftV2_C": dict(kind="drift", size=(1.1, 0.9, 0.3),  seed=93),
    "BS_IceRockV2_A":   dict(kind="ice", size=(1.2, 1.0, 0.8),  crystals=7,  seed=94),
    "BS_IceRockV2_B":   dict(kind="ice", size=(2.0, 1.5, 1.2),  crystals=11, seed=95),
    "BS_IceRockV2_C":   dict(kind="ice", size=(0.8, 0.7, 0.5),  crystals=5,  seed=96),
}

# orçamento (triângulos) por família — conferido na auditoria (E5). 28/11/2026: o usuário pediu para NÃO economizar
# polígonos (low poly já é muito mais leve que realista): forma e facetas primeiro; LOD nas árvores (centenas de cópias).
BUDGET = {"pine": (1000, 2600), "spruce": (900, 2400), "dead": (400, 1200), "bush": (300, 900), "grass": (60, 260),
          "fern": (150, 500), "rock": (200, 1600), "wood": (200, 800)}

# paleta (nova = ★, entra no Palette do builder): ver Captures/Vegetation/paleta_cenario_v2.svg
NEW_COLORS = {"BS_PineTip": (0.33, 0.44, 0.22), "BS_Fern": (0.30, 0.42, 0.18), "BS_Flower": (0.86, 0.74, 0.30)}
