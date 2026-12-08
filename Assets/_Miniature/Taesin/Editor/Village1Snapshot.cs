// 태신 영역: P_TownA 를 씬에 넣지 않고 미리보기 사진을 찍는다 (Temp/Village1Shots/*.png)
// 메뉴: Tools/Taesin/중세마을1 미리보기 사진
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Miniature.Missions.EditorTools
{
    public static class Village1Snapshot
    {
        [MenuItem("Tools/Taesin/중세마을1 미리보기 사진")]
        public static void Shoot()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Miniature/Taesin/Town/P_TownA.prefab");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var town = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                town.transform.position = Vector3.zero;
                var lightGo = new GameObject("Sun");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Directional; l.intensity = 1.3f; l.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                var fill = new GameObject("Fill"); SceneManager.MoveGameObjectToScene(fill, scene);
                var l2 = fill.AddComponent<Light>(); l2.type = LightType.Directional; l2.intensity = 0.45f; l2.shadows = LightShadows.None;
                fill.transform.rotation = Quaternion.Euler(30f, 150f, 0f);

                var camGo = new GameObject("Cam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.62f, 0.64f);
                cam.fieldOfView = 40f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;

                Directory.CreateDirectory("Temp/Village1Shots");
                var c = new Vector3(6f, 3f, 0f);
                Shot(cam, "overview", c + new Vector3(-22f, 38f, -52f), c);
                Shot(cam, "front", new Vector3(0f, 14f, -42f), new Vector3(0f, 4f, 0f));
                Shot(cam, "east", new Vector3(48f, 18f, -30f), new Vector3(18f, 3f, 0f));
                Shot(cam, "top", c + new Vector3(0f, 95f, -1f), c);
                Shot(cam, "back", new Vector3(-10f, 22f, 45f), new Vector3(0f, 4f, 0f));
                Shot(cam, "plaza", new Vector3(-0.5f, 5f, -10f), new Vector3(0f, 5f, 6f));
                Shot(cam, "bridge", new Vector3(12f, 6.5f, -1.5f), new Vector3(30f, 5f, 0f));
                Debug.Log("[Village1] 미리보기 사진: Temp/Village1Shots");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("Tools/Taesin/중세마을1 계단 위에서 사진")]
        public static void StairShots()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Miniature/Taesin/Town/P_TownA.prefab");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var town = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                town.transform.position = Vector3.zero;
                var lightGo = new GameObject("Sun"); SceneManager.MoveGameObjectToScene(lightGo, scene);
                var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f; l.shadows = LightShadows.None;
                lightGo.transform.rotation = Quaternion.Euler(70f, -30f, 0f);
                var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>(); cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.62f, 0.64f);
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
                Directory.CreateDirectory("Temp/Village1Shots");
                var pts = new (string n, Vector3 p)[] { ("stairA", new Vector3(-8.3f, 0f, -3.1f)), ("stairB", new Vector3(8.1f, 0f, 1.4f)), ("stairC", new Vector3(9.4f, 0f, -6.2f)) };
                foreach (var (n, p) in pts)
                {
                    cam.orthographic = false; cam.fieldOfView = 30f;
                    Shot(cam, n + "_top", p + new Vector3(0.01f, 26f, -0.01f), p + Vector3.up * 2f);
                    cam.fieldOfView = 55f;
                    Shot(cam, n + "_out", p + new Vector3(0f, 7f, 0f) + p.normalized * 7f, p + Vector3.up * 2f);
                    Shot(cam, n + "_in", p + new Vector3(0f, 7f, 0f) - p.normalized * 6f, p + Vector3.up * 2f);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static void Shot(Camera cam, string name, Vector3 pos, Vector3 look)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(look);
            var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes($"Temp/Village1Shots/{name}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
