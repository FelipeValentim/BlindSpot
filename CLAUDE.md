# BlindSpot — guia para o Claude

Jogo de sobrevivência arcade em 3ª pessoa (inspirado em Boxhead), low poly estilizado com referência máxima em
*Never Be Alone*. Unity **6000.4.9f1** · URP · **Input System only** · Cinemachine 3 · AI Navigation · PC Windows.
Idioma do projeto e das conversas: **português (BR)**. Comentários de código também em português.

## Regras de trabalho

- **Polígonos no low poly (preferência do usuário, 28/11/2026):** não economizar triângulos. Low poly já é muito mais
  leve que realista/semirrealista; forma, silhueta e facetas vêm primeiro (orçamentos ~2× a tabela de partida do super
  prompt). O custo se mede na engine (CPU por objeto e draw calls pesam mais que triângulos) e se resolve com LOD.
- **Play Mode:** avise o usuário antes de entrar no Play e antes de recompilar. Ele também testa pelo editor;
  nunca recompile/reconstrua cena com o jogo rodando (hot reload gera NullReference).
- **Cenas são geradas por código.** Não edite cenas/prefabs à mão como fonte da verdade: altere
  `Assets/_Blindspot/Scripts/Editor/BlindspotSceneBuilder.cs` e rode o menu:
  - `Blindspot > Build ALL (Menu + Floresta + Neve + Vale da Mina)` → refaz todas as cenas jogáveis abaixo, na ordem certa
  - `Blindspot > Build Vale da Mina (modo Defesa)` → `Scenes/Scene_TD_ValeDaMina.unity` (ver seção Modo Defesa)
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
  A correção do tronco (`maxRunLean`) vai no osso Spine; `spineEven` reparte entre barriga e peito para a coluna
  curvar por igual (sem isso, no jog: barriga −12° e peito +36° = tronco "quebrado"; agora +12°/+19°).
  Conferir poses com `PoseRender.Render(clip, velocidade, slot, agachado, [mirando,] t, png)` (3 vistas + tronco +
  pitch/tombo/yaw da cabeça + inclinação de cada trecho da coluna; ideal: tombo ≤ 3°, exceto mirando com arma longa
  ≈ −8° = rosto na coronha; trechos da coluna com diferença ≤ ~10°).
  Pulo/aterrissagem usam os clipes próprios `JumpAir`/`Land` (os da UAL abrem os joelhos ~0,6 m).
- **Empunhadura**: `Blindspot > Debug > Weapon Hold Preview` (com a cena aberta) roda o `PlayerWeaponRig` real em cada arma
  e mede a distância mão→grip (ideal ~5 cm = palmOffset; >8 cm = braço não alcança). Armas longas usam postura de lado
  (`stanceYaw` 52° no fuzil/shotgun) e `Grip_L` perto da caixa da culatra; ao mexer em `holdOffset`/`Grip_L`, rode a ferramenta.
  Ela (e o `PoseRender`) também mede **mão dentro da arma** (`Editor/HandPenetration.cs`: vértices da mão já deformados
  vs. peças da arma, profundidade máx. e onde fica). Até ~1,4 cm são dedos encostando; acima disso a mão aparece
  atravessando: mova o empty `Grip_R/L` no Blender para a SUPERFÍCIE da peça (o centro da mão fica no empty).
  `WeaponHoldPreview.GripLNudge` testa um deslocamento do `Grip_L` sem reexportar; `PoseRender.CloseUpSupportHand`
  fecha as 3 vistas na mão de apoio. Toda arma nova: rode a prévia nos dois personagens antes de aprovar.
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
- **Efeitos de luz e atmosfera (28/11/2026, adaptados do Technical Driver)** — `BlindspotSceneBuilder.Atmosphere.cs`,
  `SetupAtmosphere(sol, AtmosKind, câmera)` em floresta, neve, Vale da Mina e menu; valores por mapa em `AtmosPreset`;
  em jogo, componente `Atmosphere` (objeto "Atmosphere", `[ExecuteAlways]`, zera os globais no `OnDisable`):
  1) sombra de nuvem = cookie `VFX/Textures/T_CloudShadow.png` no sol (rolado pelo `Atmosphere`; apague o PNG para regerar,
     o `.meta` fica). Sol baixo (13–24°) ⇒ luz direta fraca no chão: a nuvem tira 70% (com 40% mudava 3,6% dos pixels);
  2) folhagem translúcida contra o sol: materiais de `FoliageMats` no shader **gerado** `Shaders/Foliage.shader`
     ("Blindspot/Foliage" = URP Lit + `BSTranslucency.hlsl` no fragmento ForwardLit, keyword `_BS_TRANSLUCENT`) —
     regerar com `Tools/gen_foliage_shader.py` quando o URP mudar; nunca editar à mão. A fórmula usa o MATIZ da folha
     (cor / maior canal): `albedo²` do Technical Driver some com as cores escuras chapadas do low poly;
  3) névoa por altura + brilho do sol + raios: `Shaders/Atmosphere.shader` num `FullScreenPassRendererFeature`
     "Atmosphere" do `PC_Renderer`, **antes do pós** (antes dos transparentes travou a GPU no Technical Driver). Passa
     direto em câmera ortográfica (ícones) e em cena sem o componente. A floresta já tinha feixes falsos (`LightShafts`):
     raios de tela moderados lá;
  5) partículas `AmbientFX` só na floresta (`AmbientParticles`: emissor 4 m à frente da câmera, partículas no mundo):
     poeira dourada, paina, agulhas caindo (Vale da Mina já tem `DustMotes`; a neve tem a nevasca);
  6) cor: menos contraste e sombras abertas (`ShadowsMidtonesHighlights`) nos três perfis; neve menos azul saturada.
  Lens flare ficou de fora de propósito (sol de frente atrapalharia a mira).
  Conferir: `AtmosphereProbe.CaptureScenes(tag)` / `Capture(tag, quadrosTempo)` (Editor) → `Captures/Atmos/<cena>_<vista>_<tag>.png`
  com câmeras fixas (costas, contraluz, afavor, alto). Custo medido na floresta 1080p (editor, com pós): quadro ~4,3 ms;
  atmosfera ~0,6 ms; translucidez, nuvem e partículas abaixo do ruído (±0,3 ms). Partículas só simulam no Play.
- **Cenário v2 (28/11/2026, super prompt low poly E0–E8)** — `Tools/Blender/bs_vegetation.py` (cotas em `bs_veg_cotas.py`,
  verificação em `bs_veg_checks.py`: lineups, closes, diorama antes/depois na luz do jogo, `audit_v2`, `lod_sheet`) gera
  `Models/Vegetation/BS_*V2_*[_Snow].fbx`: pinheiros ×4, abetos ×3, mortas ×3, arbustos ×3, grama ×4, samambaias ×3, pedras ×4,
  tronco/toco/galhos; só no gelo: montes de neve ×3 e pedras de gelo ×3 (`generate_vegetation()` e `generate_vegetation(True)`).
  Substitui pinheiros/arbustos/grama/pedras de `bs_environment.py` na floresta, neve e menu (os FBX antigos ficam no projeto,
  sem uso). Pivô no chão; LODs `_LOD0.._LOD2` por Decimate (árvores 3, arbusto/pedra/tronco 2) viram LODGroup no import; FBX de
  um nível ganha LODGroup no builder (senão a grama nunca some de longe). Espalhamento: `BlindspotSceneBuilder.Vegetation.cs`
  (`ScatterVegetationV2`: samambaia ao pé das árvores, madeira caída no bosque, pedras em grupos, flores nas clareiras; neve
  com capim seco, montes e gelo) com `PlaceVeg` (cápsula no tronco, MeshCollider só do LOD0 em pedra/madeira, plantas sem
  colisão nem sombra, alturas de LOD por tipo). Custo: floresta 707 mil triângulos no LOD0 (antes 227 mil), quadro igual
  (4,1–4,4 ms).
- **Vento e passagem** — `Shaders/BSWind.hlsl` no VÉRTICE de todas as passadas do `Foliage.shader` gerado (a sombra acompanha).
  Os pesos vêm da **UV0** gravada pelo `bs_vegetation.py` (`apply_wind_uv`: árvore u=(z/H)², v=tremor; planta u=(z/H)^1,5,
  v=2+u; rígido 0) — os materiais da paleta não usam textura e o mesmo material serve árvore e arbusto, então o perfil vem
  da malha. Quem não tem UV (pedra, terreno, modelos antigos) fica parado. Fase da onda pela posição no MUNDO do vértice (o
  cenário é estático e o static batching zera o pivô). Tronco/madeira/neve/flor também no shader Foliage, sem translucidez
  (`WindOnlyMats`), para a copa e a neve não se separarem do tronco. Componente `FoliageWind` (objeto "FoliageWind" de cada
  mapa): vento (mesma direção das nuvens, rajada por ruído) e `_BSInteractors[8]` = player, carro mais perto e zumbis mais
  próximos do player (só no Play). Conferido no Play: grama muda sozinha com o tempo e abre em volta das pernas do player.
- HUD v2: barra de itens central (ícones renderizados dos modelos em `UI/Icon_*.png` a cada build) + medidor em arco
  (`UI/UI_Ring.png`, vida = `fillAmount`) + pílula de status. Sem tremor de câmera no tiro (`CameraJuice.weaponShakeEnabled`).
- Armas: peças móveis exportadas como sub-objetos (`Mag`, `Slide`, `Pump`) + empties `Bolt`/`Port`; o
  `PlayerWeaponRig` coreografa a recarga por `WeaponSystem.ReloadProgress` (`ReloadStyle.Magazine`/`Shells`) e toca
  os sons segmentados (`MagOut`, `MagIn`, `BoltRack`, `ShellInsert`, `PumpAction`).
- **Metralhadora "Martelo"** (5ª arma, tecla 5, combo 50; desenho próprio, super prompt low poly E0–E7): `bs_weapons.py lmg()`
  com cotas em `bs_lmg_cotas.py` e verificação em `bs_lmg_checks.py` (`render_stage`, `render_close`, `audit` com linha de
  base em `Captures/LMG/E5_intersecoes_base.json`, `render_moving`) → `Models/BS_LMG.fbx` (`export_lmg()`; 2.888 triângulos,
  6 materiais, peças `Cover`/`Mag` + empties `Cover_Hinge`, `Muzzle`, `Grip_R/L`, `Bolt`, `Port`). `ReloadStyle.Belt`:
  `PlayerWeaponRig.BeltChoreo` dá um tranco na trava (a tampa vai até ~20° com a mão e sobe sozinha até 65°; eixo
  calculado pela dobradiça e pelo `Muzzle`), puxa a caixa, busca outra na CINTURA esquerda (caixa não cabe no colete),
  encaixa, empurra a tampa pelo MEIO até fechar e arma o ferrolho. Pose própria (`beltReloadEuler/Offset`): arma desce à
  altura do peito — com a pose do pente a tampa subia até a cabeça e o braço passava por trás dela. Som `SoundId.ShootLMG` (CC0).
  Postura: `stanceYaw` 32°, `holdOffset` (0,14; −0,12; 0,13) — com 52° o braço direito atravessava o peito (Lobo).
  `Grip_L` 1,5 cm abaixo do guarda-mão (mão entrava 2,4 cm; agora 1,4).
  Alça de transporte deslocada 5 cm para a esquerda: no centro ela tapava a massa de mira na 1ª pessoa. Pega medida
  (Weapon Hold Preview) nos dois personagens: mãos a 5–6 cm; `PoseRender.Skin` escolhe o personagem das prévias.
- Material novo no Blender ⇒ adicionar a cor no `Palette` do builder (senão o FBX importa material errado).
- **SFX gravados (Freesound, CC0)**: `Tools/Audio/freesound_sfx.py` (rodar no Blender: `build_sfx()` ou
  `build_sfx(only=("ShootRifle",))`) baixa, corta e normaliza em `Assets/_Blindspot/Audio/SFX/<SoundId>_<n>.wav` e
  atualiza `Audio/CREDITS.md`. Chave em `%USERPROFILE%\.freesound_key` (ver `D:/GameDev/CREDENCIAIS_API.md`).
  `FootstepSnow_*` substitui `Footstep` no mapa de neve. Só os sons de UI continuam sintetizados por
  `Tools/Audio/bs_sfx.py` (o set `RECORDED` impede que ele sobrescreva os gravados). O builder carrega as variações no
  `SoundManager` pelo prefixo. Python do Blender: `"D:/GameDev/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I ...`.
  `SoundId` novo sempre no FIM do enum (serializado como inteiro). Acústica de ar livre: `OPEN_AIR` (0.2) escala
  toda a reverberação assada nos clips; os AudioSources ignoram reverb zones. Não há AudioMixer no projeto.
- `WeaponSystem.unlockAllForTesting` (padrão `true`) libera as 5 armas desde o início; desligue para voltar ao killstreak.
- Depois de mudar scripts: compilar, conferir o Console (os avisos `NoSubscription` do pacote Unity AI são irrelevantes).

## Veículos (mapas de ondas: floresta e neve)

- **3 carros dirigíveis** (`BlindspotSceneBuilder.Vehicles.cs`, tabela `Cars` de `CarSpec`: modelo, rodas, massa, motor,
  câmbio, colisores, escala dos mostradores): `Car_GT` (próprio: GT cupê laranja, substituiu o antigo muscle car amarelo), `Car_F599` e `Car_Panamera` (low poly CC-BY 4.0 de
  kulonee — créditos em `Models/Vehicles/CREDITS.md`, obrigatórios nos créditos do jogo). O builder procura um trecho livre da
  estrada para cada um (senão nasce em cima de carcaça/barril e capota).
- **Física** (`Vehicles/VehicleController`): WheelColliders, curva de torque, câmbio automático de 6 marchas, diferencial
  aberto RWD, ABS/TCS/ESC, limite de esterço pela aderência, Ackermann, barras anti-rolagem, downforce/arrasto, freio de mão.
  Medir com `VehicleTestBench.Setup("F599")` + `Accel/Brake/Corner(kmh, volante)/Handbrake/Park` (no Play pausado, com o
  `VehicleDriver` desligado — ele regrava as entradas do teclado todo quadro). Referência (muscle antigo, mesma física): 0-100 5,0 s;
  F599 4,3 s / 100-0 32 m; Panamera 4,9 s / 34 m; todos estáveis em curva a 80 e 120 km/h.
- **Controles** (`VehicleDriver` no player): F entra/sai (sai abaixo de 16 km/h), W/S/A/D, Espaço freio de mão,
  **V alterna câmera de perseguição ↔ primeira pessoa** (lembrada entre carros). `VehicleCamera` (ordem −100, antes do
  CinemachineBrain) tem o modo interno nos olhos do empty `DriverEye`: free-look com recentralização, olhar entra na curva,
  cabeça empurrada pelas acelerações, near clip 0,03.
- **Interior/primeira pessoa** (`VehicleCockpit`): volante (`SteeringWheel`) e ponteiros (`Needle_Speed`, `Needle_Rpm`) são
  sub-objetos do FBX com pivô no centro de giro; o eixo vem do empty `<peça>_Axis` (gravado pelo builder no espaço do pai;
  ângulo positivo = horário para o motorista). Só na câmera interna: retrovisor ao vivo (câmera de ré → RenderTexture num quad
  sobre os empties `RearMirror`/`RearMirror_N`, espelhada) e luz de cabine sem sombra. Vidro `BS_CarGlass` é Lit transparente,
  dupla face e sem sombra; forro `BS_CarLining` dupla face.
- **Padrão de arte dos carros** (obrigatório): low poly FACETADO esculpido, nível das referências em `Tools/Reference`
  (casca única por seções transversais — ≥ 24 seções × ≥ 13 pontos —, vincos, para-lamas saltados, faróis/grade embutidos;
  nada de caixa sobre caixa). Como há primeira pessoa, **todo carro precisa de interior completo** (painel, instrumentos,
  console, bancos, forros de porta, pedais, retrovisor, quebra-sóis, cintos). Conferir sempre por render antes de dar como
  pronto: `Tools/Blender` + o script de prévia da cabine (vistas FP, passageiro, corte de cima/lado, externa).
- **Modelos**: `bs_vehicles.py` → `BS_CarGT`/`BS_CarWheel` (função genérica `interior(a, cfg)` com dicionário de medidas da
  cabine, ex. `GT_CABIN`; para-brisa largo com coluna A diagonal à parte, largura em metros limitada a meio segmento;
  caixas de roda escuras; roda 20" com `revolve()` — NUNCA loft com perfil que vai e volta em X: o loft orienta cada anel
  pela direção do percurso, espelha os anéis e as faces cruzam o centro virando um disco). `bs_refcars.py` converte os .glb de
  `Tools/Reference`: janelas = faces na cor (0,06; 0,09; 0,11) da textura-paleta (exceto teto) → vidro; casca duplicada para
  dentro como forro (com abas na borda das janelas); mesmo `interior()` com as medidas tiradas por raio (`REFCARS`); rodas
  dianteira/traseira separadas; textura em `Models/Vehicles/Textures/<ID>_Base|_Emit.png` (Point, sem mipmap) no material
  `BS_<ID>Body`. Material novo ⇒ cor no `Palette` do builder (as do interior já estão).
- **Entrar/sair animado** (`VehicleDriver.EnterRoutine/ExitRoutine`, clipes da UAL nos estados `Car_Walk`, `Car_Open`,
  `Car_SitEnter`, `Car_Drive`, `Car_SitExit` do Animator do player, sem transições automáticas): anda até o empty
  `DoorPoint_L/R`, puxa a maçaneta, a porta abre (`VehicleDoors`: peças `Door_L/R` com pivô na dobradiça + empty
  `Door_X_Axis`; o builder testa o sinal que abre para fora), senta, a porta bate. Sair = inverso (abaixo de 4 km/h; acima
  disso pula fora na hora). O motorista fica visível: `DriverRig` (no objeto do Animator, camada base com IK Pass) prende o
  osso Hips no empty `Seat`, põe as mãos no aro às 10h10 (punho 7,5 cm para fora do aro) e os pés nos pedais por IK, e
  esconde a cabeça só na câmera interna. Banco = assoalho + `seat_h` (0,22; Panamera 0,26) e olho = quadril + 0,60: mais
  alto, o capacete do player atravessa o teto. Portas do GT saem da casca (`in_door`); as do F599/Panamera são recortadas
  da malha com `bisect_plane` nos planos da porta (região `door` em `REFCARS`), levando o forro de porta do interior.
- Camada 11 Vehicle (ignora Enemy na física); atropelamento por OverlapBox; NavMeshObstacle só esculpe parado.
- Câmbio: reduções pelo giro das RODAS (não do motor — a embreagem patinando segurava ~3.400 rpm e o carro ficava preso em
  marcha alta) e 1ª direto abaixo de 2 m/s; controle de tração dosa com piso de 35% (zerar matava o acelerador em trancos/
  obstáculos); o Rigidbody é acordado ao acelerar (WheelCollider não acorda o corpo).
- HUD dirigindo: velocímetro no centro de baixo; a barra de armas e a linha de teclas do HUD de a pé somem (`hideWhileDriving`).
- **Colisores do cenário**: `Col.Box` agora gera MeshCollider com o formato da malha (`MeshColliders`), em `PlaceEnv` e `PlaceQ`.
  Nunca use a caixa do bounds do modelo inteiro: o poste caído virava uma laje invisível da largura da cruzeta atravessando a
  estrada (carro travava), cercas quebradas fechavam os vãos e pedras tinham quinas no ar. Árvores: cápsula só no tronco.

## Modo LIVRE (aba LIVRE do menu: floresta ou neve)

- `Core/GameSession.FreeMode` (estático, gravado pelo `MainMenu` ao abrir o mapa — `MapEntry.freeMode`): sem ondas
  (`WaveSpawner` não roda `RunWaves`), as 4 armas liberadas, todos os itens de construção liberados sem limite e com
  espera curta (`PlacementSystem.MaxActive`/`freeModeCooldown`), HUD mostra "MODO LIVRE".
- **Colocar zumbis**: tecla **Z** abre a 2ª página do modo construção (TAB troca itens/zumbis). Itens
  `Data/Placeable_Z_*` (criados em `BuildSpawner`; `PlaceableData.zombieVariant` = índice em `WaveSpawner.variants`,
  `placeRange` 30 m). O ponto mirado é projetado no chão por raio; `WaveSpawner.SpawnAt` usa o pool e a IA normal (o zumbi
  já caça o jogador). Fantasma do zumbi: componentes removidos em ordem de dependência (scripts → juntas → resto → Rigidbody).
- Testar no editor: no Play, `GameSession.FreeMode = true` e `SceneManager.LoadScene(...)` (o Play recarrega o domínio e zera
  o estático; abrir a cena direto = modo ONDAS).

## Modo DEFESA (tower defense estilo Sanctum + Bloons TD)

- Menu: abas **ONDAS / DEFESA / LIVRE** (`MainMenu.modes`, último modo salvo em PlayerPrefs). Defesa = mapa **Vale da Mina**.
- **Mapa** (`BlindspotSceneBuilder.Quarry.cs` + `Tools/Blender/bs_quarry.py`): pedreira ao entardecer, cava em patamares
  (fundo 0 · bancadas 3,5/7 · paredão 12+), estratos coloridos nos paredões, trilhos sobre a trilha, mina (entrada) a oeste,
  forte (base) no platô leste via rampa. A trilha `TDTrail` (C#) = `TRAIL_UNITY` (Python) — **mude nos dois** (Chaikin ×3 igual).
  Modelos: `Models/Quarry` (terreno 1 m/célula com material por triângulo, trilhos, portal, castelo de mineração,
  escavadeira, esteira, barracos, lampiões com `LightPoint`, paliçada, torre de vigia, portão, minério, rochas).
- **Sistema** (`Scripts/TowerDefense`, builder `BlindspotSceneBuilder.TD.cs`, dados em `Data/TD`):
  `TDPath` (pontos densos, inimigos andam por distância — sem NavMesh), `TDEnemy` (blindado/camuflado/regenerador/
  fortificado/chefe com filhos; tiro do jogador em blindado = 20%), `Tower` (6 tipos, 3 caminhos × 4 níveis, regra do
  BTD6: 2 caminhos e só um além do nível 2; prioridade de alvo), `TDGameManager` (dinheiro, vidas, ondas, pools; G onda,
  H auto, T 2×), `TDBuildSystem` (B constrói, E abre o painel com cursor livre — `GameManager.CursorFree`), `TDEffects`
  (traçantes/raios/granadas em pool), `TDHud`. Torres na camada Barricade (o jogador esbarra, mas mira/atira através).
  Modelos das torres: `Tools/Blender/bs_towers.py` → `Models/Towers` (base hexagonal + `Head` giratória + `Muzzle`).
  ⚠️ Peça dentro de peça (neto) sai invertida no FBX — mantenha só filhos diretos da raiz.
- **Equilíbrio**: tabelas em `CreateTowerData`/`CreateTDWaves` (20 ondas: camuflados na 6, blindados na 8, Colosso na 10,
  Behemoth na 20). Teste automático: no Play da cena, `TDAutoPlayer.Run(frames, timeScale)` (execute_code, blocos de
  ~7000 frames; os primeiros frames compilam shaders e são lentos). 1ª simulação: até a onda 10 sem vazar com 3 torres →
  inimigos +20% de vida e recompensas +50%. ⚠️ Blocos longos nas ondas finais derrubaram o editor (crash D3D12);
  use blocos menores (~3000) depois da onda 10 e não fique capturando render durante a simulação.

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
- Bota compartilhada pelos jogáveis: `p_boot()` (biqueira arredondada, sola no contorno do pé, cadarço). O player usa
  `a.legacy_bevel_main = True`: mantém de propósito as cores que ele sempre teve no jogo (as faces principais das caixas
  chanfradas ficavam no material 0 por um bug antigo do `box()`, já corrigido para os outros modelos). Com `False`, o
  colete, os bolsos e as joelheiras saem nas cores "de projeto" (escuras).

## Personagens jogáveis (seção PERSONAGEM do menu)

- **Todos os jogáveis usam o MESMO esqueleto** (`PLAYER_JOINTS`, 19 ossos). A troca não mexe no rig: `Player/PlayerSkin`
  (no Player e no `CharacterPreview` do menu) substitui malha e materiais do SkinnedMeshRenderer do Visual e remapeia os
  ossos pelo nome — Animator/avatar Humanoid, mocap da UAL, IK das armas, `DriverRig` e 1ª pessoa seguem iguais. O
  renderer é desligado/religado na troca (senão o buffer de skinning fica do tamanho antigo: "Rendering stopped ...
  vertex stride"). Índice salvo em PlayerPrefs `Blindspot.Character` (0 = player padrão); o `MainMenu` grava (◀ ▶) e o
  `PlayerSkin.Awake` aplica em todos os modos.
- Lista no builder: `PlayableSkins()` (FBX) + `Characters` (nome/descrição). Personagem novo = FBX com o mesmo esqueleto,
  exportado com as MESMAS opções do player (`export(..., animated=True)`), materiais na `Palette`, entrada nas duas listas.
- **Sargento Lobo** (original, comando dos anos 80): `Tools/Blender/bs_commando.py` → `Models/BS_PlayerCommando.fbx`
  (`export_commando()`), 4,8 mil triângulos, 13 materiais, sem clipes (usa os do player). Etapas e verificações do super
  prompt low poly: `render_stage`, `studio_renders` (estúdio/floresta/neve/valores), `audit_lobo` (L5 + linha de base de
  interseções em `Captures/Lobo/E5_intersecoes_base.json`), `pose_tests` (corrida, agachado, mira, dirigindo, braços para
  cima, por IK no próprio esqueleto), `feet_closeup`, `make_lobo` (E7: remove faces sempre ocultas — só as que ficam
  dentro de outra peça na pose de descanso E nas 5 poses). Renders em `Captures/Lobo`; paleta em `Captures/paleta_sgt_lobo.svg`.
- Luz de cabine do carro (`VehicleCockpit`): à frente e um pouco acima do olho, intensidade 0,55 — perto dos antebraços,
  a pele nua do Lobo estourava.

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
