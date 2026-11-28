using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Sonda de visual/custo dos efeitos de luz e atmosfera (sem Play). Câmeras FIXAS em relação ao player e ao sol, para o
    /// antes/depois sair sempre no mesmo enquadramento:
    ///   costas   — 3ª pessoa aproximada (atrás do ombro), olhando para a frente do player;
    ///   contraluz — na altura dos olhos, olhando PARA o sol (folhagem translúcida, brilho do sol, raios);
    ///   afavor   — de costas para o sol (cor, sombra de nuvem no chão);
    ///   alto     — 16 m acima, olhando o mapa de cima (névoa por altura, nuvens no terreno).
    /// Render pela câmera do jogo (Camera.main copiada: pós-processamento incluído). Saída: Captures/Atmos/&lt;cena&gt;_&lt;vista&gt;_&lt;tag&gt;.png.
    /// Tempo: média de N renders de cada vista com leitura da GPU a cada quadro (força a sincronia; 2ª rodada vale).
    /// Uso: AtmosphereProbe.Capture("antes") na cena aberta, ou CaptureScenes("antes") nas 3 cenas jogáveis.
    /// </summary>
    public static class AtmosphereProbe
    {
        public static readonly string[] Scenes =
        {
            "Assets/_Blindspot/Scenes/Scene_ApocalypticForest.unity",
            "Assets/_Blindspot/Scenes/Scene_SnowForest.unity",
            "Assets/_Blindspot/Scenes/Scene_TD_ValeDaMina.unity",
        };

        public static string CaptureScenes(string tag, int timingFrames = 0)
        {
            if (EditorApplication.isPlaying) return "Saia do Play.";
            var log = new List<string>();
            foreach (var s in Scenes)
            {
                EditorSceneManager.OpenScene(s, OpenSceneMode.Single);
                log.Add(Capture(tag, timingFrames));
            }
            return string.Join("\n", log);
        }

        public static string Capture(string tag, int timingFrames = 0, int width = 1280, int height = 720)
        {
            var player = Object.FindAnyObjectByType<PlayerController>();
            var main = Camera.main;
            var sun = RenderSettings.sun;
            if (player == null || main == null || sun == null) return "cena sem player/câmera/sol";
            string scene = Path.GetFileNameWithoutExtension(EditorSceneManager.GetActiveScene().path).Replace("Scene_", "");
            Directory.CreateDirectory("Captures/Atmos");

            Transform p = player.transform;
            Vector3 P = p.position;
            Vector3 toSun = -sun.transform.forward; toSun.y = 0f; toSun.Normalize();
            var views = new (string name, Vector3 pos, Vector3 look)[]
            {
                ("costas", P - p.forward * 3.4f + Vector3.up * 2.0f + p.right * 0.7f, P + p.forward * 8f + Vector3.up * 1.1f),
                ("contraluz", P + Vector3.up * 1.7f - toSun * 2f, P + Vector3.up * 3.2f + toSun * 30f),
                ("afavor", P + Vector3.up * 1.9f + toSun * 2f, P + Vector3.up * 0.8f - toSun * 30f),
                ("alto", P + Vector3.up * 16f + toSun * 10f, P - toSun * 40f),
            };

            var go = new GameObject("__AtmosProbeCam");
            go.hideFlags = HideFlags.HideAndDontSave;
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            var mainData = main.GetComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = mainData == null || mainData.renderPostProcessing;
            data.antialiasing = mainData != null ? mainData.antialiasing : AntialiasingMode.None;
            data.renderShadows = true;
            cam.enabled = false;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var log = new List<string>();
            try
            {
                foreach (var v in views)
                {
                    go.transform.position = v.pos;
                    go.transform.rotation = Quaternion.LookRotation(v.look - v.pos, Vector3.up);
                    cam.Render(); cam.Render();                       // 2ª: TAA/histórico e sombras assentam
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Captures/Atmos/{scene}_{v.name}_{tag}.png", tex.EncodeToPNG());
                    if (timingFrames > 0) log.Add($"{v.name} {Time(cam, rt, tex, timingFrames):0.00} ms");
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
            }
            return $"{scene}: " + (log.Count > 0 ? string.Join(" · ", log) : "4 vistas salvas");
        }

        /// <summary>Média (ms) de N renders com leitura de 1 pixel da GPU a cada quadro; roda 2× e devolve a 2ª.</summary>
        static double Time(Camera cam, RenderTexture rt, Texture2D tex, int n)
        {
            double ms = 0;
            for (int round = 0; round < 2; round++)
            {
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < n; i++)
                {
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                    RenderTexture.active = null;
                }
                ms = sw.Elapsed.TotalMilliseconds / n;
            }
            return ms;
        }
    }
}
