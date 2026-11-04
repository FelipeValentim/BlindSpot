# BlindSpot — guia para o Claude

Jogo de sobrevivência arcade em 3ª pessoa (inspirado em Boxhead), low poly estilizado com referência máxima em
*Never Be Alone*. Unity **6000.4.9f1** · URP · **Input System only** · Cinemachine 3 · AI Navigation · PC Windows.
Idioma do projeto e das conversas: **português (BR)**. Comentários de código também em português.

## Regras de trabalho

- **Play Mode:** avise o usuário antes de entrar no Play e antes de recompilar. Ele também testa pelo editor;
  nunca recompile/reconstrua cena com o jogo rodando (hot reload gera NullReference).
- **Cenas são geradas por código.** Não edite cenas/prefabs à mão como fonte da verdade: altere
  `Assets/_Blindspot/Scripts/Editor/BlindspotSceneBuilder.cs` e rode o menu:
  - `Blindspot > Build ALL (Menu + Floresta + Neve)` → refaz as três cenas jogáveis abaixo, na ordem certa
  - `Blindspot > Build Main Menu` → `Scenes/Scene_MainMenu.unity` (índice 0 do Build Settings; cards de mapa usam
    as miniaturas `UI/Thumb_Forest|Thumb_Snow.png`, capturadas ao montar cada mapa)
  - `Blindspot > Build Apocalyptic Forest Scene` → `Scenes/Scene_ApocalypticForest.unity` (golden hour)
  - `Blindspot > Build Snow Forest Scene` → `Scenes/Scene_SnowForest.unity` (mesmo layout, modelos `*_Snow`, nevasca,
    lanterna ligada). Floresta e neve saem da mesma `BuildOutdoorScene(snow)`.
  - `Blindspot > Build MVP Scene` → `Scenes/Blindspot_Arena.unity` (arena noturna original)
  - `Scenes/Scene_Arena_Backup.unity` é cópia de segurança e não é sobrescrita.
  Todos refazem materiais (paleta `BS_*`), import dos FBX, WeaponData, VFX, animators e prefabs.
  Em jogo: ESC solta o mouse, ESC+M volta ao menu; o game over também tem botão MENU.
- **Modelos e animações são gerados por script no Blender** (`Tools/Blender`, fora de Assets). Nunca edite o FBX
  manualmente; edite o script, reexporte e rode o builder. No Blender (Scripting):
  ```python
  exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_characters.py", encoding="utf-8").read()); generate_characters()   # ou only=("player",)
  exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_weapons.py", encoding="utf-8").read()); generate_weapons()
  exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_environment.py", encoding="utf-8").read()); generate_environment()            # floresta
  exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_environment.py", encoding="utf-8").read()); generate_environment(snow=True)   # *_Snow
  ```
- Terreno: grade `GRID_N=104` (1,25 m) com material escolhido por triângulo; o asfalto é a malha própria
  `BS_RoadStrip` (segue o traçado e `surface()`, +4 cm) — não pinte estrada nas células do terreno (vira degrau).
- Zumbis: `ZombieAI` gira o corpo (`agent.updateRotation = false`, `turnSharpness`) — não suba o `angularSpeed`.
  Corpos ficam `corpseLifetime` (90 s) congelados no chão (máx. `maxCorpses` 30) e só somem fora da tela.
  NavMesh: o builder fixa o agente do bake em raio 0,38 m (`EnsureNavMeshAgentSettings`); portas/vãos de
  construções precisam de ≥ 1,6 m, senão a NavMesh fecha e o zumbi fica parado na janela (caminho parcial).
- **Player Humanoid + mocap**: `BS_Player` importa como Humanoid e usa os clipes da Universal Animation Library
  (Quaternius, CC0) em `Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx` (clipes `UAL_*`, sem root
  motion). Blend 1D por `Speed` (m/s com sinal; ré = clipe ao contrário); `timeScale` = velocidade do jogo ÷
  velocidade nativa do clipe (Walk 0,98 · Jog 5,36 · Sprint 8,25 · Crouch 0,75 m/s) — mude as duas juntas;
  cadência muito abaixo de 1 (ex.: 0,86) deixa a corrida \"saltitante\".
  Strafe = `PlayerAnimator` gira o quadril (±75°) + inclinação de peso na coluna (arrancar/frear/curva).
  Os clipes próprios do `bs_characters.py` continuam no FBX mas não são usados pelo player.
  ⚠️ O manequim da UAL está de costas na Unity: a rotação da raiz dos clipes NÃO pode ser "baked"
  (`lockRootRotation = false`, `keepOriginalOrientation = false`; o player descarta o root motion) — senão o personagem
  anda de costas. Para conferir sem Play: menu `Blindspot > Debug > Locomotion Preview` → `Captures/locomotion_preview.png`
  (visto de trás; o log mostra a direção do corpo, que deve oscilar em torno de +Z).
  `PlayerAnimator` corrige o retarget: alinha os joelhos (valgo) e limita o pé que "chicoteia" para fora no balanço.
  Correndo, também filtra o balanço frente/trás e o gingado lateral do tronco e limita a inclinação a ~12°
  (`torsoStabilize`, `rollStabilize`, `maxRunLean`); o `PlayerWeaponRig` gira o peito em torno do PRÓPRIO eixo do tronco
  (girar em torno do vertical com o tronco inclinado jogava o tronco de lado/para frente conforme o `stanceYaw` da arma).
  Medir com `RunSwayProbe.Measure("UAL_Jog_Fwd_Loop", 5f)` (varredura do tronco em cm, pistola × fuzil; hoje jog 6 cm,
  sprint 8 cm de lado, 1 cm frente/trás; também mede o yaw da cabeça vs. mira, que deve ficar em 0° —
  `headCounterYaw` = 1, menos que isso a cabeça herda a torção `stanceYaw` das armas longas) e `TorsoMotionProbe.Measure(clip, ...)` (pitch/torção/sobe-desce da cabeça).
  Agachado, o tronco é endireitado para no máx. 15° (`maxCrouchLean`) e os ombros nivelados: o clipe de agachar da UAL
  inclina 46° e, com arma longa, o giro do peito para a mira tombava o tronco e afundava a cabeça na arma.
  A cabeça é nivelada no fim do `PlayerWeaponRig` (`headLevel` 0,9: olhos na horizontal, olhando na altura da mira;
  `reloadLookDown` baixa o olhar na recarga) — sem isso, com arma longa ela tombava ~28° (jog/sprint/agachado).
  Conferir poses com `PoseRender.Render(clip, velocidade, slot, agachado, [mirando,] t, png)` (3 vistas + tronco +
  pitch/tombo/yaw da cabeça; ideal: tombo ≤ 3°, exceto mirando com arma longa ≈ −8° = rosto na coronha).
  Pulo/aterrissagem usam os clipes próprios `JumpAir`/`Land` (os da UAL abrem os joelhos ~0,6 m).
- **Empunhadura**: `Blindspot > Debug > Weapon Hold Preview` (com a cena aberta) roda o `PlayerWeaponRig` real em cada arma
  e mede a distância mão→grip (ideal ~5 cm = palmOffset; >8 cm = braço não alcança). Armas longas usam postura de lado
  (`stanceYaw` 52°) e `Grip_L` perto da caixa da culatra; ao mexer em `holdOffset`/`Grip_L`, rode a ferramenta.
- **Modo construção (tecla B)** — `Player/PlacementSystem` + `Combat/PlaceableData` (Data/Placeable_*.asset, ordem =
  slots 1..0). 10 itens liberados por onda: Barricada, Barril, Arame farpado, Sacos de areia, Mina, Torreta, Espinhos,
  Estação médica, Isca sonora, Torreta pesada. Modelos em `Tools/Blender/bs_props.py` → `Models/Props` (peças móveis:
  `Head`/`Spikes`/`Supply`, empties `Muzzle`/`LightPoint`); prefabs `Place_*` montados em `CreatePlaceables()`.
  Comportamentos: `Sentry`, `ZoneTrap` (arame/espinhos/mina), `MedStation`, `Decoy`, `DestroyOnDeath`; explosões via
  `Combat/Explosions.Detonate`. Estruturas sólidas ficam na camada Barricade (zumbis atacam quando bloqueados).
- **Zumbis (5 variantes)**: Padrão, Corredor (onda 2), Inchado (3, `ZombieExploder`), Tanque (4), Cuspidor (5,
  `ZombieSpitter` + `AcidBlob`/`AcidPuddle`). Comportamentos extras herdam de `Enemies/ZombieBehaviour` (o `ZombieAI`
  consulta `HoldPosition`/`TryAttack`); isca sonora sobrescreve o alvo (`ZombieAI.Goal`). Horda a cada 5 ondas.
- Primeira pessoa: tecla V (`PlayerController.IsFirstPerson`) → perfil FP da `TacticalCamera`, cabeça com escala ~0
  e arma reposicionada no `PlayerWeaponRig` (`firstPersonOffset`/`firstPersonAimLift`).
- **Cápsulas ejetadas**: `WeaponData.shellKind` (Pistol/Rifle/ShotgunHull) → `VFXManager.EjectShell` emite 1 partícula
  (cilindro, colisão com o mundo) no sistema único `VFX_Shells`, saindo do empty `Port`; o `WeaponSystem` agenda o som
  `ShellDrop*` ~0,7 s depois (na neve, volume ×0,35).
- **Indicador de dano**: `PlayerHealth` → `GameEvents.PlayerHitFrom(direção)` → `UI/DamageIndicator` (4 arcos
  `UI_DamageArc` em volta da mira; guarda a direção no mundo; golpes do mesmo lado reaproveitam o arco).
- **Ambiência**: `Audio/AmbientAudio` toca o fundo `Audio/Ambience/Amb_Forest|Amb_Snow.wav` (estéreo, streaming, loop
  sem emenda feito por `build_ambience()` no `freesound_sfx.py`, que escolhe o trecho mais estável) e, a cada 14–32 s,
  um corvo/lobo 3D a 24–42 m em volta do jogador (emissor próprio, não rouba vozes do SoundManager).
- Iluminação: floresta em contraluz (sol a 13°) e neve têm uma `Fill Light` direcional oposta ao sol, sem sombra
  (`AddFillLight`) — sem ela o chão, o player e os zumbis viravam silhueta preta olhando para o sol.
- HUD v2: barra de itens central (ícones renderizados dos modelos em `UI/Icon_*.png` a cada build) + medidor em arco
  (`UI/UI_Ring.png`, vida = `fillAmount`) + pílula de status. Sem tremor de câmera no tiro (`CameraJuice.weaponShakeEnabled`).
- Armas: peças móveis exportadas como sub-objetos (`Mag`, `Slide`, `Pump`) + empties `Bolt`/`Port`; o
  `PlayerWeaponRig` coreografa a recarga por `WeaponSystem.ReloadProgress` (`ReloadStyle.Magazine`/`Shells`) e toca
  os sons segmentados (`MagOut`, `MagIn`, `BoltRack`, `ShellInsert`, `PumpAction`).
- Material novo no Blender ⇒ adicionar a cor no `Palette` do builder (senão o FBX importa material errado).
- **SFX gravados (Freesound, CC0)**: `Tools/Audio/freesound_sfx.py` (rodar no Blender: `build_sfx()` ou
  `build_sfx(only=("ShootRifle",))`) baixa, corta e normaliza em `Assets/_Blindspot/Audio/SFX/<SoundId>_<n>.wav` e
  atualiza `Audio/CREDITS.md`. Chave em `%USERPROFILE%\.freesound_key` (ver `D:/GameDev/CREDENCIAIS_API.md`).
  `FootstepSnow_*` substitui `Footstep` no mapa de neve. Só os sons de UI continuam sintetizados por
  `Tools/Audio/bs_sfx.py` (o set `RECORDED` impede que ele sobrescreva os gravados). O builder carrega as variações no
  `SoundManager` pelo prefixo. Python do Blender: `"D:/GameDev/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I ...`.
  `SoundId` novo sempre no FIM do enum (serializado como inteiro). Acústica de ar livre: `OPEN_AIR` (0.2) escala
  toda a reverberação assada nos clips; os AudioSources ignoram reverb zones. Não há AudioMixer no projeto.
- `WeaponSystem.unlockAllForTesting` (padrão `true`) libera as 4 armas desde o início; desligue para voltar ao killstreak.
- Depois de mudar scripts: compilar, conferir o Console (os avisos `NoSubscription` do pacote Unity AI são irrelevantes).

## Arquitetura (baixo acoplamento)

- `Core/GameEvents` — barramento estático de eventos (assinar em OnEnable/OnDisable). Sistemas não se referenciam.
- `Core/Health` + `IDamageable` (guarda ponto e direção do último impacto) — player, zumbis e barricadas.
- `Player/PlayerController` — movimento (andar 2,2 · correr 5,0 · sprint 7,6 · agachado 1,5 m/s; aceleração 14 / freada 20),
  pulo com coyote time,
  agachar com checagem de teto, mira por raycast do centro da tela; implementa `IAimProvider`
  (`AimPoint`, `SpreadMultiplier`, `AimPitch`, `IsAiming/IsSprinting/IsCrouching/IsAirborne`).
- `Player/PlayerAnimator` (ordem 90) — Speed (com sinal), Crouch, Airborne; giro do quadril e inclinação de peso.
- `Player/PlayerAimRig` (ordem 100) — pitch da mira em Spine/Neck.
- `Player/PlayerWeaponRig` (ordem 110) — tronco alinhado à mira (yaw do Chest + `stanceYaw` da arma), pivô da arma
  ancorado no pescoço, sprint baixa a arma, recarga inclina, **recuo por mola** (coice, empinada, desvio, tranco do
  tronco) e **IK de 2 ossos** das mãos nos empties `Grip_R`/`Grip_L` da arma. Os braços NÃO têm curvas nos clipes.
  `ProceduralBone` desfaz offsets quando o Animator não reescreve o osso (evita rotação acumulada).
- `Camera/TacticalCamera` — perfis de CinemachineThirdPersonFollow (explorar/mirar/sprint/agachado; player à esquerda).
  `CameraJuice` — impulse/shake e hit stop. `RearViewCamera` — retrovisor PiP (escondido: `MirrorEnabled=false`, tecla Q).
- `Combat/WeaponData` (ScriptableObject: dano, cadência, juice, `holdOffset`, `stanceYaw`, `supportUnderBarrel`),
  `WeaponSystem` (o `Grip_R` do modelo fica na origem do soquete), `Projectile` (raycast + pool), `ExplosiveBarrel`.
- `Enemies/ZombieAI` (NavMeshAgent, hit flash, knockback, ragdoll), `Ragdoll`, `WaveSpawner` (3 variantes).
- `VFX/VFXManager` (pools + decals), `Audio/SoundManager` (pitch aleatório) + `ProceduralSfx`, `UI/UIManager`.

## Personagens (bs_characters.py)

- Lofts facetados contínuos com pesos de até 2 ossos por vértice; frente = −Y no Blender (+Z na Unity); +X = esquerda.
- Player: 19 ossos (Hips > Spine > Chest > Neck > Head, Clavicle_L/R > UpperArm > LowerArm > Hand, pernas), bind em "A".
  Clipes: Idle, Breath (camada aditiva `UpperBodyBreath` com AvatarMask Chest/Clavículas/Neck), Walk/Run ×8, Sprint,
  CrouchIdle, Crouch ×4, JumpAir, Land.
- Zumbis (Padrão, Corredor, Tanque): 16 ossos (sem Chest/clavículas — compatível com o Ragdoll). Clipes: Idle, Walk,
  Run, Attack, Hit.
- Convenção de rotação dos ossos nos clipes: X positivo = inclinar para frente/levantar; yaw > 0 = para a esquerda.

## Layers

6 Player · 7 Enemy · 8 Environment · 9 Projectile · 10 Barricade. Colisão Player×Enemy desligada.

## Zonas de acerto (implementado)

`ZombieAI.ModifyDamage` (via `Health.DamageModifier`) classifica o impacto pela altura em relação aos ossos da pose
atual — o zumbi tem uma cápsula só: acima do `Neck` (e a < 0,45 m da cabeça na horizontal) = **cabeça ×2,5** (jato de
sangue extra); abaixo do joelho `LowerLeg_*` + 12 cm = **perna ×0,75 e manca** (`ApplySlow` 0,45 por 1,6 s).
Só conta com `HitContext.Precise`, que o `Projectile` do jogador liga durante o `TakeDamage` — explosão, torreta e
armadilha não dão tiro na cabeça. Cada acerto mirado dispara `GameEvents.EnemyHit(ponto, zona, matou)` → `UI/HitMarker`
(4 traços na mira: branco acerto, amarelo cabeça, vermelho abate) + sons `HitMarker`/`Headshot` (sintetizados em
`bs_sfx.py`; `generate(only=("HitMarker", "Headshot"))` regera só esses).
Ideias futuras: braço (golpe mais fraco), duas pernas = rasteja.
