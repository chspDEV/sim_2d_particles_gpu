using System;
using ParticleSim.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ParticleSim.Editor
{
    [InitializeOnLoad]
    public static class UnityMcpLinuxBindBootstrapper
    {
        static UnityMcpLinuxBindBootstrapper()
        {
            Environment.SetEnvironmentVariable("MCP_BIND", "127.0.0.1");
        }
    }

    public sealed class ParticleSimSetupWindow : EditorWindow
    {
        private Label _statusLabel;

        [MenuItem("ParticleSim/Setup Project & Scene")]
        public static void ShowWindow()
        {
            ParticleSimSetupWindow wnd = GetWindow<ParticleSimSetupWindow>();
            wnd.titleContent = new GUIContent("ParticleSim Setup");
            wnd.minSize = new Vector2(400, 210);
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingLeft = 12;
            root.style.paddingRight = 12;
            root.style.paddingTop = 12;
            root.style.paddingBottom = 12;

            Label header = new Label("ParticleSim 2D — Buraco Negro & Planetas");
            header.style.fontSize = 14;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginBottom = 8;
            root.Add(header);

            Label desc = new Label(
                "Configura Main Camera, ParticleSimulator2D, ParticleRenderer2D, BenchmarkRunner, Input Actions (Point/Click/RightClick) e HUD em UI Toolkit (PT-BR).");
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginBottom = 12;
            root.Add(desc);

            Button btnSetupAll = new Button(SetupAll)
            {
                text = "Configurar Cena e Inputs"
            };
            btnSetupAll.style.height = 32;
            btnSetupAll.style.marginBottom = 8;
            root.Add(btnSetupAll);

            _statusLabel = new Label("Pronto.");
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            root.Add(_statusLabel);
        }

        private void SetupAll()
        {
            try
            {
                SetupScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
                if (_statusLabel != null)
                {
                    _statusLabel.text = "Cena configurada! Dê Play e use o clique direito para mover o Buraco Negro.";
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (_statusLabel != null)
                {
                    _statusLabel.text = $"Erro: {ex.Message}";
                }
            }
        }

        private static void SetupScene()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                cam = camGo.AddComponent<Camera>();
                camGo.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = 13.5f;
            cam.backgroundColor = new Color(0.05f, 0.055f, 0.08f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(0f, 0f, -10f);

            GameObject simGo = GameObject.Find("ParticleSimulation");
            if (simGo == null)
            {
                simGo = new GameObject("ParticleSimulation");
            }

            ParticleSimulator2D simulator = simGo.GetComponent<ParticleSimulator2D>() ?? simGo.AddComponent<ParticleSimulator2D>();
            ParticleRenderer2D renderer = simGo.GetComponent<ParticleRenderer2D>() ?? simGo.AddComponent<ParticleRenderer2D>();
            BenchmarkRunner benchmark = simGo.GetComponent<BenchmarkRunner>() ?? simGo.AddComponent<BenchmarkRunner>();

            ComputeShader computeShader = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Shaders/ParticleCollision.compute");
            Shader instancedShader = Shader.Find("ParticleSim/ParticleInstanced");

            InputActionReference pointRef = null;
            InputActionReference clickRef = null;
            InputActionReference rightClickRef = null;
            UnityEngine.Object[] inputAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions");
            foreach (UnityEngine.Object obj in inputAssets)
            {
                if (obj is InputActionReference actionRef && actionRef.action != null)
                {
                    if (actionRef.action.name == "Point") pointRef = actionRef;
                    else if (actionRef.action.name == "Click") clickRef = actionRef;
                    else if (actionRef.action.name == "RightClick") rightClickRef = actionRef;
                }
            }

            SerializedObject simSo = new SerializedObject(simulator);
            simSo.FindProperty("_collisionComputeShader").objectReferenceValue = computeShader;
            simSo.FindProperty("_mainCamera").objectReferenceValue = cam;
            simSo.FindProperty("_pointAction").objectReferenceValue = pointRef;
            simSo.FindProperty("_clickAction").objectReferenceValue = clickRef;
            simSo.FindProperty("_rightClickAction").objectReferenceValue = rightClickRef;
            simSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject rendSo = new SerializedObject(renderer);
            rendSo.FindProperty("_simulator").objectReferenceValue = simulator;
            rendSo.FindProperty("_instancedShader").objectReferenceValue = instancedShader;
            rendSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject benchSo = new SerializedObject(benchmark);
            benchSo.FindProperty("_simulator").objectReferenceValue = simulator;
            benchSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject hudGo = GameObject.Find("ParticleHUD");
            if (hudGo == null)
            {
                hudGo = new GameObject("ParticleHUD");
            }

            UIDocument uiDoc = hudGo.GetComponent<UIDocument>() ?? hudGo.AddComponent<UIDocument>();
            SimulatorHUDView hudView = hudGo.GetComponent<SimulatorHUDView>() ?? hudGo.AddComponent<SimulatorHUDView>();

            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/SimulatorPanelSettings.asset");
            if (panelSettings == null)
            {
                panelSettings = CreateInstance<PanelSettings>();
                panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                panelSettings.match = 0.5f;
                AssetDatabase.CreateAsset(panelSettings, "Assets/UI/SimulatorPanelSettings.asset");
            }

            VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/SimulatorHUD.uxml");
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = uxml;

            SerializedObject hudSo = new SerializedObject(hudView);
            hudSo.FindProperty("_uiDocument").objectReferenceValue = uiDoc;
            hudSo.FindProperty("_simulator").objectReferenceValue = simulator;
            hudSo.FindProperty("_renderer").objectReferenceValue = renderer;
            hudSo.FindProperty("_benchmarkRunner").objectReferenceValue = benchmark;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
