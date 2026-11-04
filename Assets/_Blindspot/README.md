# BLINDSPOT — Unity 6 · URP · Input System · Cinemachine 3 · AI Navigation

Arcade survival em terceira pessoa inspirado em Boxhead, com a mecânica do **retrovisor tático (PiP)**:
uma câmera nas costas renderiza para uma Render Texture na HUD; segurar **Q** expande o espelho, escurece a
visão frontal e redireciona a mira para trás (tiro às cegas, mais dispersão, andar mais lento).

Estética: low poly estilizado com referência máxima em *Never Be Alone* — humanoides com ombros estruturados e
roupa tática em camadas, zumbis com roupas rasgadas e silhuetas curvadas. Duas cenas:
- **Scene_ApocalypticForest** (principal): floresta de pinheiros ao pôr do sol, estrada abandonada, carros
  destruídos, postes caídos, ruína de concreto com trepadeiras, viaduto quebrado, névoa dourada e raios de luz.
- **Blindspot_Arena** / **Scene_Arena_Backup**: o mapa noturno original (luar frio, lâmpadas de sódio, lanterna).

> **Retrovisor temporariamente escondido.** Para reativar: marque `Mirror Enabled` no componente
> `RearViewCamera` (objeto *RearCamera*) ou mude `MirrorEnabled = true` no topo do `BlindspotSceneBuilder` e
> rode o builder. Desligado, o espelho some da HUD, a câmera traseira não renderiza e Q não faz nada.

## Como rodar

1. Abra `Assets/_Blindspot/Scenes/Scene_ApocalypticForest.unity` (ou `Blindspot_Arena.unity`) e aperte **Play**.
2. Para recriar: **Blindspot > Build Apocalyptic Forest Scene** ou **Blindspot > Build MVP Scene** (arena).
   Ambos refazem materiais, import dos FBX, animators, VFX e prefabs; cada um gera sua cena, luz, NavMesh própria,
   player, câmeras, HUD e managers. Ajustes manuais feitos na cena são sobrescritos — ajuste prefabs/
   ScriptableObjects ou o próprio builder. Na primeira execução, a floresta copia a arena para
   `Scene_Arena_Backup.unity` (não é sobrescrito depois).
3. Para regerar modelos no Blender (aba Scripting), com `Tools/Blender` no `sys.path`:
   - personagens e animações: `import bs_characters; bs_characters.generate_characters()`
   - cenário da floresta: `import bs_environment; bs_environment.generate_environment()`
   - armas e props da arena: `bs_generate_assets.py`
   Depois rode o builder na Unity.

## Controles

| Ação | Tecla |
|---|---|
| Mover | WASD (relativo à câmera) — corrida é o padrão |
| Sprint | Segurar SHIFT (só para frente; não funciona agachado/mirando; bloqueia 0,35 s após atirar) |
| Pular | ESPAÇO (se agachado, levanta) |
| Agachar | C alterna · CTRL segura (só levanta se houver espaço acima) |
| Mirar (zoom) | Segurar Botão direito — câmera aproxima, anda devagar, menos dispersão |
| Atirar | Clique esquerdo (Uzi: segure) |
| Retrovisor tático | Q (quando o espelho estiver ativado) |
| Trocar arma | 1, 2, 3 ou Scroll |
| Recarregar | R |
| Barricada | B (máx. 3 ativas) |
| Soltar o mouse | ESC (clique trava de novo) |

## Estrutura

```
Assets/_Blindspot/
  Animation/  AC_Player (Blend Tree 2D) · AC_BS_Zombie / Runner / Tank (Locomotion 1D + Attack/Hit)
  Data/       Weapon_Pistol / Weapon_Uzi / Weapon_Shotgun (inclui parâmetros de juice)
  Materials/  Paleta BS_* (URP Lit, cores chapadas), lâmpadas emissivas, decal de sangue
  Models/     FBX do Blender — personagens riggados (16 ossos) + armas + estruturas
  Prefabs/    Zombie, ZombieRunner, ZombieTank (com ragdoll), Projectile, Barricade, ExplosiveBarrel
  Scenes/     Scene_ApocalypticForest, Blindspot_Arena, Scene_Arena_Backup (+ NavMesh de cada uma)
  Settings/   BS_PostFX (arena) · BS_PostFX_Forest (Bloom quente, ACES, Vignette, Depth of Field ao fundo)
  VFX/        VFX_BloodSplatter, VFX_BloodBurst, VFX_ImpactDust, VFX_MuzzleFlash, VFX_Explosion,
              VFX_BulletTrail + texturas/materiais de partícula gerados
  Scripts/
    Core/     GameEvents, Health/IDamageable (guarda ponto e força do último impacto), GameManager
    Player/   PlayerController, PlayerAnimator (blend tree), PlayerAimRig (mira no tronco), PlayerHealth, BarricadePlacer
    Camera/   TacticalCamera (perfis de câmera), RearViewCamera (retrovisor), CameraJuice (shake, recuo, hit stop)
    Combat/   WeaponData, WeaponSystem, Projectile, Barricade, ExplosiveBarrel
    Enemies/  ZombieAI, Ragdoll, WaveSpawner (variantes por peso/onda)
    VFX/      VFXManager (pools + decals), VfxLightFlash, LightFlicker
    Audio/    SoundManager (pitch aleatório, 3D), ProceduralSfx
    UI/       UIManager
    Editor/   BlindspotSceneBuilder
  Models/Environment/  Terreno, pinheiros, árvore morta, arbustos, grama, rochas, carros, poste, cerca,
                       ruína e viaduto (floresta)
Tools/Blender/  bs_lowpoly.py (biblioteca: loft com pesos, perfis chanfrados, rig, keyframes, export)
                bs_characters.py (player + 3 zumbis + animações)
                bs_environment.py (cenário da floresta)
                bs_generate_assets.py (armas e props da arena)
```

## Câmera tática e locomoção

**TacticalCamera** (no `PlayerFollowCamera`) mistura perfis de `CinemachineThirdPersonFollow` + FOV conforme o
estado do PlayerController — player sempre enquadrado à esquerda (ombro direito):

| Perfil | Ombro (x, y, z) | Distância | Braço vertical | FOV |
|---|---|---|---|---|
| Exploração | 0.55, 0.15, 0 | 2.3 | 0.25 | 55 |
| Mira | 0.60, 0.12, 0 | 1.2 | 0.20 | 40 |
| Sprint | 0.50, 0.18, 0 | 2.7 | 0.25 | 63 |
| Agachado | 0.55, 0.10, 0 | 2.0 | 0.20 | 52 |

A transição usa suavização exponencial (velocidade 9; 14 ao mirar). Agachado, o CharacterController cai de
1,8 m para 1,15 m e o `CameraTarget` desce de 1,55 m para 1,05 m.

**PlayerController**: andar 2,6 · correr 4,6 · sprint 7,2 · agachado 2,1 m/s; pulo 1,1 m com *coyote time* 0,12 s.
Dispersão: no ar ×2,5, sprint ×2, mira ×0,45, agachado ×0,7.

**Animator (AC_Player)**: *Stand* (Blend Tree 2D: Idle com respiração, Walk/Run em 8 direções, Sprint) ↔ *Crouch*
(CrouchIdle + 4 direções) pelo bool `Crouch`; *JumpAir* via AnyState com `Airborne`; *Land* curto ao tocar o chão.
O **PlayerAimRig** roda depois do Animator e alinha tronco/pescoço ao pitch da mira em qualquer estado.

## Armas na mão: PlayerWeaponRig

Roda depois do Animator: alinha o tronco à mira (com giro de postura por arma), posiciona a arma a partir da base do
pescoço apontando para o AimPoint, abaixa no sprint, inclina na recarga e aplica **recuo por mola amortecida**
(coice, empinada, desvio lateral e tranco do tronco). As mãos vão para os empties `Grip_R`/`Grip_L` das armas por
**IK de 2 ossos** com cotovelos guiados. Ajuste por arma em `Data/Weapon_*.asset`: `holdOffset`, `stanceYaw`,
`kickBack`, `kickAngle`, `recoilYaw`, `supportUnderBarrel`. Armas em escala real: pistola ~19 cm, Uzi ~47 cm, shotgun ~96 cm.

## Personagens, rig e animações

- Modelos gerados por script (`bs_characters.py`): malhas contínuas de tronco/braços/pernas com anéis extras e
  pesos suavizados (2 ossos por vértice) em ombros, cotovelos, quadril e joelhos — topologia pronta para dobrar.
- **Player**: capuz com abertura frontal, barba, cachecol, jaqueta, colete com placa, bolsos, rádio, alças, mochila
  laranja com saco de dormir e machadinha, coldre na coxa, bolso cargo, joelheiras e botas com sola.
  Cabeça com mandíbula, maçãs, barba, sobrancelhas, orelhas e cabelo estilizado (topete varrido). Esqueleto com Chest e
  clavículas (19 ossos). 26 clipes: Idle, Breath (camada aditiva da parte de cima), Walk/Run × 8, Sprint, CrouchIdle,
  Crouch × 4, JumpAir, Land. Os braços não são animados nos clipes: o IK do PlayerWeaponRig os controla.
- **Zumbis** (Idle, Walk/Run, Attack, Hit): Padrão (roupas rasgadas, 60 hp), Corredor (magro, curvado, 35 hp, rápido,
  a partir da onda 2) e Tanque (macacão de operário, capacete, 260 hp, lento, golpe pesado, a partir da onda 3).
  A velocidade da animação acompanha a do NavMeshAgent (`MoveSpeedMul`). O dano do golpe sai no "frame de impacto"
  (`attackWindup`), não no início da animação.

## Game juice e física

| Sistema | Onde | O que faz |
|---|---|---|
| Sangue no impacto | ZombieAI → VFXManager.Blood | Pedaços low poly (mesh) + névoa no ponto exato do raycast, na direção do tiro; chance de decal no chão |
| Hit feedback | ZombieAI | Flash branco (MaterialPropertyBlock), micro congelamento da animação, hit-stun, knockback e animação Hit (com cooldown) |
| Ragdoll | Ragdoll + ZombieAI | Na morte o Animator desliga, a física assume e o osso mais próximo do tiro recebe o impulso; depois de 3 s o corpo congela, afunda e volta ao pool |
| Tiro em corpo caído | Projectile | Empurra o ragdoll e gera sangue |
| Muzzle flash | WeaponSystem → VFX_MuzzleFlash | Estrela aditiva + cone de faíscas + fumaça + flash de luz real |
| Rastro | VFX_BulletTrail | TrailRenderer aditivo nos projéteis |
| Impacto no cenário | Projectile → VFX_ImpactDust | Lascas, faíscas e poeira + som de impacto |
| Screen shake | CameraJuice + Cinemachine Impulse | Por tiro (`WeaponData.screenShake`, forte na shotgun), explosões (por distância) e dano no player |
| Recuo da arma | CameraJuice | Coice do modelo (`kickBack`/`kickAngle`) + recuo de câmera (`recoil`) |
| Hit stop | CameraJuice | 35 ms em kills, 70 ms ao tomar dano (com cooldown) |
| Barril explosivo | ExplosiveBarrel | Dano por distância (fere o player também), arremessa ragdolls, reação em cadeia, shake |

## Balanceamento rápido

| Onde | O quê |
|---|---|
| `Data/Weapon_*.asset` | dano, cadência, dispersão, pente, combo para desbloquear, shake, coice, flash |
| `Prefabs/Zombie*.prefab` (ZombieAI) | velocidade, vida, dano, windup, knockback, impulso da morte, hit stun |
| `WaveSpawner` | quantidade por onda, ritmo, pesos e onda mínima de cada variante |
| `GameManager` | limiares do multiplicador de combo |
| `_Managers/CameraJuice` | duração do hit stop, intensidade do shake |
| `_Managers/VFXManager` | tamanho dos pools, vida/limite dos decals de sangue |

## Próxima etapa planejada — Hit Zones

`HitBox.cs` nos colliders por osso que o ragdoll já cria (cabeça, tronco, braços, pernas) → cabeça crítico,
pernas reduzem mobilidade (manco → rastejando), braços enfraquecem o ataque, sangue direcionado por região.
