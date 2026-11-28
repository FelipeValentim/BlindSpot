using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Teste de equilíbrio do modo Defesa sem ninguém jogando: no Play (pausado), avança frames com EditorApplication.Step
    /// enquanto um "jogador mediano" constrói/melhora torres num plano fixo assim que tem dinheiro e inicia as ondas.
    /// Uso (execute_code, já no Play da cena Scene_TD_ValeDaMina): TDAutoPlayer.Run(3000, 2f) — repetir até o fim.
    /// O relatório traz vidas no início de cada onda, dinheiro, abates e vazamentos.
    /// </summary>
    public static class TDAutoPlayer
    {
        struct Act
        {
            public int tower;        // >= 0: construir esta torre (índice do TDBuildSystem) em 'spot'
            public Vector2 spot;
            public int target;       // tower < 0: melhorar a torre construída nº 'target' no caminho 'path'
            public int path;
            public static Act Build(int t, float x, float z) => new Act { tower = t, spot = new Vector2(x, z) };
            public static Act Up(int target, int path) => new Act { tower = -1, target = target, path = path };
        }

        // Torres (índice do TDBuildSystem): 0 Metralhadora · 1 Canhão · 2 Sniper · 3 Lança-chamas · 4 Tesla · 5 Morteiro.
        // Act.Up(n, caminho): n = ordem de construção — #0 MG, #1 MG, #2 Canhão, #3 Tesla, #4 Sniper, #5 Chamas, #6 Morteiro, #7 Canhão.
        static readonly Act[] Plan =
        {
            Act.Build(0, -12f, 14f), Act.Build(0, 3f, 8f), Act.Up(0, 2), Act.Up(0, 2),            // MG #0 com radar (camuflados na onda 6)
            Act.Up(1, 0), Act.Up(1, 0),                                                            // MG #1 perfurante (blindados na 8)
            Act.Build(1, -24f, 2f), Act.Up(2, 0),
            Act.Build(4, 20f, -6f), Act.Build(2, 3f, -4f), Act.Up(4, 1), Act.Up(4, 0),             // tesla, sniper com luneta
            Act.Build(3, -20f, -6f), Act.Up(0, 1), Act.Up(0, 1),
            Act.Up(2, 0), Act.Up(3, 0), Act.Up(3, 1),
            Act.Build(5, 36f, -14f), Act.Up(4, 0),
            Act.Up(0, 2), Act.Up(3, 0), Act.Up(5, 0), Act.Up(5, 0), Act.Up(6, 0), Act.Up(6, 0),
            Act.Up(2, 1), Act.Up(2, 1), Act.Up(5, 2), Act.Up(5, 2), Act.Up(6, 1), Act.Up(4, 0), Act.Up(3, 1),
            Act.Build(1, 20f, 12f), Act.Up(7, 0), Act.Up(7, 0), Act.Up(1, 1), Act.Up(1, 1),
            Act.Up(2, 0), Act.Up(5, 0), Act.Up(0, 2), Act.Up(3, 0), Act.Up(6, 0), Act.Up(4, 0),
            Act.Up(2, 0), Act.Up(3, 0), Act.Up(5, 0), Act.Up(6, 0), Act.Up(7, 1), Act.Up(7, 1), Act.Up(1, 0),
        };

        static readonly List<Tower> placed = new List<Tower>();
        static readonly StringBuilder log = new StringBuilder();
        static int next, lastWave = -1;

        public static void Reset() { placed.Clear(); log.Clear(); next = 0; lastWave = -1; }

        public static string Run(int frames, float timeScale)
        {
            if (!EditorApplication.isPlaying) return "Entre no Play da cena Scene_TD_ValeDaMina primeiro.";
            var gm = TDGameManager.Instance;
            var build = TDBuildSystem.Instance;
            if (gm == null || build == null) return "Cena sem modo Defesa.";
            if (gm.WaveNumber == 0 && !gm.WaveRunning) Reset();
            EditorApplication.isPaused = true;
            Time.timeScale = timeScale;
            // sem render e sem som: cada Step vira só lógica (dezenas de vezes mais rápido)
            var cams = Camera.allCameras;
            foreach (Camera c in cams) c.enabled = false;
            AudioListener.volume = 0f;
            try { Simulate(gm, build, frames); }
            finally
            {
                foreach (Camera c in cams) if (c != null) c.enabled = true;
                AudioListener.volume = 1f;
            }
            string state = $"ONDA {gm.WaveNumber}/{gm.TotalWaves}  vidas {gm.Lives}  $ {gm.Money}  abates {gm.Kills}  vazaram {gm.Leaked}  vivos {TDEnemy.Active.Count}  plano {next}/{Plan.Length}  t={Time.time:0}s{(gm.Finished ? (gm.Lives > 0 ? "  >>> VITÓRIA" : "  >>> DERROTA") : "")}";
            return state + log;
        }

        static void Simulate(TDGameManager gm, TDBuildSystem build, int frames)
        {
            for (int i = 0; i < frames && !gm.Finished; i++)
            {
                if (i % 15 == 0) TryActions(gm, build);
                if (!gm.WaveRunning)
                {
                    log.Append($"\n onda {gm.WaveNumber + 1,2}: vidas {gm.Lives,3}  $ {gm.Money,6}  torres {placed.Count} (níveis {Levels()})");
                    gm.StartNextWave();
                }
                EditorApplication.Step();
            }
        }

        static string Levels()
        {
            var sb = new StringBuilder();
            foreach (Tower t in placed) if (t != null) sb.Append($"{t.Data.displayName.Substring(0, 3)} {t.Tiers[0]}{t.Tiers[1]}{t.Tiers[2]}, ");
            return sb.ToString().TrimEnd(',', ' ');
        }

        static void TryActions(TDGameManager gm, TDBuildSystem build)
        {
            while (next < Plan.Length)
            {
                Act a = Plan[next];
                if (a.tower >= 0)
                {
                    TowerData d = build.Towers[a.tower];
                    if (gm.Money < d.cost) return;
                    Vector3 p = new Vector3(a.spot.x, 50f, a.spot.y);
                    if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 100f, 1 << 8)) p = hit.point;
                    if (gm.Path.DistanceTo(p) < gm.Path.HalfWidth + 0.85f) { log.Append($"\n  (local sobre a trilha: {a.spot})"); next++; continue; }
                    gm.TrySpend(d.cost);
                    var go = Object.Instantiate(d.prefab, p, Quaternion.identity);
                    var t = go.GetComponent<Tower>();
                    t.Init(d, d.cost);
                    t.Mode = a.tower == 2 ? TargetMode.Strong : TargetMode.First;
                    placed.Add(t);
                }
                else
                {
                    if (a.target >= placed.Count || placed[a.target] == null) { next++; continue; }
                    Tower t = placed[a.target];
                    if (t.IsPathLocked(a.path)) { next++; continue; }
                    UpgradeTier tier = t.NextTier(a.path);
                    if (tier == null) { next++; continue; }
                    if (gm.Money < tier.cost) return;
                    gm.TrySpend(tier.cost);
                    t.ApplyUpgrade(a.path);
                }
                next++;
            }
        }
    }
}
