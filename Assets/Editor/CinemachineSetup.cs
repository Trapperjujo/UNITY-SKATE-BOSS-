using UnityEngine;
using UnityEditor;
using Unity.Cinemachine;
using UnityEngine.InputSystem;
using UnityEditorInternal;

namespace BossSkate.Editor
{
    public class CinemachineSetup : EditorWindow
    {
        [MenuItem("Tools/BOSS/Setup Cinemachine for Player")]
        public static void SetupPlayerCamera()
        {
            // 1. Find the Player
            GameObject player = GameObject.Find("The Boss@Skateboarding");
            if (player == null)
            {
                // Try searching for parts of the name if exact match fails
                GameObject[] allObjects = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
                foreach (var obj in allObjects)
                {
                    if (obj.name.Contains("The Boss"))
                    {
                        player = obj;
                        break;
                    }
                }
            }

            if (player == null)
            {
                EditorUtility.DisplayDialog("Setup Error", "Could not find 'The Boss@Skateboarding' in the scene. Please make sure your FBX is placed in the Hierarchy.", "OK");
                return;
            }

            // 2. Setup Cinemachine Camera
            GameObject vcamObj = new GameObject("Player Follow Camera");
            var vcam = vcamObj.AddComponent<CinemachineCamera>();
            
            // 3. Configure Follow and LookAt
            vcam.Follow = player.transform;
            vcam.LookAt = player.transform;

            // 4. Set some default "Pro" settings for Skateboarding
            var thirdPerson = vcamObj.AddComponent<CinemachineThirdPersonFollow>();
            // Position the camera slightly behind and above
            thirdPerson.CameraDistance = 5f;
            thirdPerson.CameraSide = 0f;
            thirdPerson.VerticalArmLength = 1.5f;

            // 5. Ensure the Main Camera has a Brain
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.GetComponent<CinemachineBrain>() == null)
            {
                mainCam.gameObject.AddComponent<CinemachineBrain>();
            }

            Selection.activeGameObject = vcamObj;
            Undo.RegisterCreatedObjectUndo(vcamObj, "Create Cinemachine Camera");
            
            EditorUtility.DisplayDialog("Success", "Cinemachine Follow Camera created and linked to " + player.name + "!", "Awesome");
        }

        [MenuItem("Tools/BOSS/Setup Full Player (Physics + Camera)")]
        public static void FullSetup()
        {
            // 1. Find the Player
            GameObject player = GameObject.Find("The Boss@Skateboarding");
            if (player == null)
            {
                player = Selection.activeGameObject;
            }

            if (player == null)
            {
                EditorUtility.DisplayDialog("Setup Error", "Please select 'The Boss@Skateboarding' in the Hierarchy first.", "OK");
                return;
            }

            // 2. Add Rigidbody
            var rb = player.GetComponent<Rigidbody>();
            if (rb == null) rb = player.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            // 3. Add Capsule Collider
            var col = player.GetComponent<CapsuleCollider>();
            if (col == null) col = player.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.9f, 0);
            col.radius = 0.3f;
            col.height = 1.8f;

            // 4. Add Skateboard Controller
            var controller = player.GetComponent<BossSkate.SkateboardController>();
            if (controller == null) controller = player.AddComponent<BossSkate.SkateboardController>();
            controller.groundLayer = LayerMask.GetMask("Default"); // Default ground layer

            // 5. Add Player Input
            var input = player.GetComponent<PlayerInput>();
            if (input == null) input = player.AddComponent<PlayerInput>();
            
            // Try to find the input actions asset
            string[] guids = AssetDatabase.FindAssets("InputSystem_Actions t:InputActionAsset");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
                input.defaultControlScheme = "Keyboard&Mouse";

                // Fix: Set the Default Map to "Player" so it knows which actions to use
                input.defaultActionMap = "Player";
                
                // Fix: Set behavior to "Send Messages" so OnMove and OnJump work automatically
                input.notificationBehavior = PlayerNotifications.SendMessages;
            }

            // 6. Disable Root Motion (So physics can jump)
            var animator = player.GetComponent<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }

            // 7. Setup Cinemachine (Re-use existing logic)
            SetupPlayerCamera();

            EditorUtility.DisplayDialog("Success", "Full Player Setup Complete! Rigidbody, Collider, and Arcade Controller added.", "Let's Skate!");
        }

        [MenuItem("Tools/BOSS/Create Skate Floor")]
        public static void CreateSkateFloor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Skate Ground";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(10, 1, 10);
            floor.layer = 0; // Default layer
            
            Undo.RegisterCreatedObjectUndo(floor, "Create Skate Floor");
            Selection.activeGameObject = floor;
            
            EditorUtility.DisplayDialog("Success", "Skate Floor created at (0,0,0)!", "OK");
        }

        [MenuItem("Tools/BOSS/Fix All Obsolete Materials")]
        public static void FixObsoleteMaterials()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model");
            int count = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    // Update to modern settings
                    importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                    importer.SaveAndReimport();
                    count++;
                }
            }
            EditorUtility.DisplayDialog("Success", "Refreshed " + count + " assets to modern Unity material settings.", "Awesome");
        }

        [MenuItem("Tools/BOSS/Make Ground Look Like Pavement")]
        public static void MakeGroundPavement()
        {
            // 1. Create Materials folder
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            {
                AssetDatabase.CreateFolder("Assets", "Materials");
            }

            string matPath = "Assets/Materials/Asphalt_Pavement.mat";
            Material asphaltMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            // 2. Create the Material if missing
            if (asphaltMat == null)
            {
                asphaltMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                asphaltMat.color = new Color(0.12f, 0.12f, 0.13f); // Deep Asphalt Gray
                asphaltMat.SetFloat("_Smoothness", 0.05f); // Very rough road
                asphaltMat.mainTextureScale = new Vector2(25, 25); // Dense tiling
                
                AssetDatabase.CreateAsset(asphaltMat, matPath);
            }

            // 3. Find the Floor
            GameObject floor = GameObject.Find("Skate Ground");
            if (floor == null)
            {
                // Fallback: try finding any object with "ground" or "floor" in name
                GameObject[] all = GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
                foreach (var obj in all)
                {
                    if (obj.name.ToLower().Contains("ground") || obj.name.ToLower().Contains("floor"))
                    {
                        floor = obj;
                        break;
                    }
                }
            }

            if (floor != null)
            {
                var renderer = floor.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = asphaltMat;
                    EditorUtility.DisplayDialog("Success", "The ground is now a realistic Asphalt Pavement!", "Let's Skate!");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Error", "Could not find a floor to paint. Use 'Create Skate Floor' first!", "OK");
            }
        }

        [MenuItem("Tools/BOSS/Make Ground Look Like A Road")]
        public static void MakeGroundRoad()
        {
            // 1. Check for texture
            string texPath = "Assets/Textures/Road_Asphalt.png";
            Texture2D roadTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            
            if (roadTex == null)
            {
                EditorUtility.DisplayDialog("Texture Not Found", "Please save the generated image to Assets/Textures/Road_Asphalt.png first!", "OK");
                return;
            }

            // 2. Create Road Material
            string matPath = "Assets/Materials/Road_Material.mat";
            Material roadMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            if (roadMat == null)
            {
                roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(roadMat, matPath);
            }

            roadMat.mainTexture = roadTex;
            roadMat.mainTextureScale = new Vector2(1, 10); // Vertical line repeating down the road
            roadMat.SetFloat("_Smoothness", 0.1f);
            
            // 3. Find and Apply
            GameObject floor = GameObject.Find("Skate Ground");
            if (floor != null)
            {
                var renderer = floor.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = roadMat;
                    EditorUtility.DisplayDialog("Success", "The road is open! Enjoy the new pavement.", "Let's Skate!");
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Error", "Could not find 'Skate Ground'. Use 'Create Skate Floor' first!", "OK");
            }
        }

        [MenuItem("Tools/BOSS/Create Test Rail")]
        public static void CreateTestRail()
        {
            // 1. Create the Rail Visual (A Box is better for grinding)
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "Test Rail (Manual Grind)";
            rail.transform.position = new Vector3(8f, 0.2f, 15f);
            rail.transform.localScale = new Vector3(0.4f, 0.2f, 12f); // Long box rail

            // 2. Add the Grindable Component
            var grindable = rail.AddComponent<BossSkate.Grindable>();
            grindable.autoJumpOff = true; 

            // 3. Set the Tag
            rail.tag = "Grindable";

            // 4. Give it a Rail Material (Dark Metal)
            var renderer = rail.GetComponent<MeshRenderer>();
            Material railMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            railMat.color = new Color(0.2f, 0.2f, 0.22f);
            renderer.sharedMaterial = railMat;

            Selection.activeGameObject = rail;
            Debug.Log("<color=yellow><b>RAIL CREATED:</b></color> New 12m Box Rail at (8, 0.2, 15). Tagged 'Grindable'!");
        }

        [MenuItem("Tools/BOSS/Fix All Environment Colliders")]
        public static void FixAllEnvironmentColliders()
        {
            MeshFilter[] allMeshes = GameObject.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            int count = 0;

            foreach (var mf in allMeshes)
            {
                if (mf.GetComponent<Collider>() == null)
                {
                    mf.gameObject.AddComponent<MeshCollider>();
                    mf.gameObject.layer = 0; 
                    count++;
                }
            }

            EditorUtility.DisplayDialog("Success", "Fixed " + count + " objects! They are now solid and ready for skating.", "Let's Skate!");
        }

        [MenuItem("Tools/BOSS/Spray Paint All Ramps")]
        public static void SprayPaintAllRamps()
        {
            // 1. Check for texture
            string texPath = "Assets/Textures/Graffiti_Concrete.png";
            Texture2D grafTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            
            if (grafTex == null)
            {
                EditorUtility.DisplayDialog("Texture Not Found", "Please save the generated graffiti image to Assets/Textures/Graffiti_Concrete.png first!", "OK");
                return;
            }

            // 2. Create Graffiti Material
            string matPath = "Assets/Materials/Graffiti_Ramp.mat";
            Material grafMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

            if (grafMat == null)
            {
                grafMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(grafMat, matPath);
            }

            grafMat.mainTexture = grafTex;
            grafMat.mainTextureScale = new Vector2(3, 3);
            grafMat.SetFloat("_Smoothness", 0.05f);
            
            // 3. Find and Apply
            MeshRenderer[] allRenderers = GameObject.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            int count = 0;

            foreach (var r in allRenderers)
            {
                string name = r.gameObject.name.ToLower();
                if (name.Contains("ramp") || name.Contains("gm-") || name.Contains("ledge") || name.Contains("rail"))
                {
                    r.sharedMaterial = grafMat;
                    count++;
                }
            }

            EditorUtility.DisplayDialog("Success", "The ramps have been sprayed! Skate park looks sick.", "Let's Shred!");
        }
        [MenuItem("Boss Tools/Create Scoring HUD")]
        public static void CreateScoringHUD()
        {
            GameObject player = GameObject.Find("The Boss@Skateboarding");
            if (player == null) player = GameObject.FindAnyObjectByType<SkateboardController>()?.gameObject;
            
            if (player == null)
            {
                EditorUtility.DisplayDialog("Error", "Could not find 'The Boss'. Please make sure the player is in the scene.", "Darn!");
                return;
            }

            // 1. Create World Space Canvas
            GameObject canvasObj = new GameObject("BossHUD_Canvas");
            canvasObj.transform.SetParent(player.transform);
            canvasObj.transform.localPosition = new Vector3(0, 2.7f, 0); // Above head
            canvasObj.transform.localScale = new Vector3(0.012f, 0.012f, 1f); // Tiny scale for world space

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            
            // 2. Fix or Create EventSystem
            var existingEventSystem = GameObject.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (existingEventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                existingEventSystem = esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
            else
            {
                // Remove legacy module if it exists
                var legacyModule = existingEventSystem.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
                if (legacyModule != null) GameObject.DestroyImmediate(legacyModule);

                // Add modern module if it's missing
                if (existingEventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
                {
                    existingEventSystem.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                }
            }

            // 3. Create Score Display
            GameObject scoreObj = new GameObject("ScoreDisplay");
            scoreObj.transform.SetParent(canvasObj.transform);
            scoreObj.transform.localPosition = Vector3.zero;
            scoreObj.transform.localScale = Vector3.one;
            
            UnityEngine.UI.Text scoreText = scoreObj.AddComponent<UnityEngine.UI.Text>();
            scoreText.text = ""; // Empty until trick
            scoreText.fontSize = 45;
            scoreText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            scoreText.fontStyle = FontStyle.Bold;
            scoreText.color = Color.yellow; // Yellow looks great for scoring
            scoreText.alignment = TextAnchor.MiddleCenter;
            scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
            scoreText.verticalOverflow = VerticalWrapMode.Overflow;

            // Add Shadow for readability
            UnityEngine.UI.Shadow shadow = scoreObj.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            shadow.effectDistance = new Vector2(2, -2);

            // 4. Anchor
            RectTransform rect = scoreObj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(500, 200);

            // Auto-Link to Controller
            SkateboardController controller = player.GetComponent<SkateboardController>();
            if (controller != null)
            {
                controller.scoreText = scoreText;
                EditorUtility.SetDirty(controller);
            }

            Selection.activeGameObject = canvasObj;
            Debug.Log("<color=green><b>POP-UP HUD CREATED:</b></color> Score will now pop above The Boss's head! EventSystem upgraded to modern Input System.");
        }

        [MenuItem("Boss Tools/Make Selected Grindable")]
        public static void MakeSelectedGrindable()
        {
            if (Selection.activeGameObject == null)
            {
                EditorUtility.DisplayDialog("Error", "Select an object first!", "Oops!");
                return;
            }

            foreach (GameObject obj in Selection.gameObjects)
            {
                // 1. Add Script
                Grindable rail = obj.GetComponent<Grindable>();
                if (rail == null) rail = obj.AddComponent<Grindable>();

                // 2. Add Collider if missing
                if (obj.GetComponent<Collider>() == null)
                {
                    obj.AddComponent<BoxCollider>();
                    Debug.Log("<color=yellow><b>AUTO-COLLIDER:</b></color> Added a Box Collider to '" + obj.name + "'. Adjust it in the Inspector!");
                }

                // 3. User Feedback
                Debug.Log("<color=green><b>GRINDABLE READY:</b></color> '" + obj.name + "' is now ready for 50-50s! Direction: Object's forward (Blue Arrow).");
            }

            EditorUtility.DisplayDialog("Success", "Selected objects are now grindable! Simon-ready! Almost time for some 50-50s!", "Let's Shred!");
        }
    }
}
// Force Recompile Timestamp: 2026-03-27_04:46:54 - Simon-ready!
