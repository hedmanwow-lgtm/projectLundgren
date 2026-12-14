using System.Collections.Generic;
using UnityEngine;

namespace CSManager.Game
{
    /// <summary>
    /// A small 3D stage behind the UI: five player figures in team colours, slowly turning.
    /// Uses the Blender-generated model from Resources/Models/PlayerFigure if present, otherwise primitives.
    /// </summary>
    public class MenuBackdrop : MonoBehaviour
    {
        private readonly List<Transform> _figures = new List<Transform>();
        private readonly List<Renderer> _tinted = new List<Renderer>();
        private Transform _stage;

        private void Start()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
            cam.transform.position = new Vector3(0f, 1.6f, -7.5f);
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);

            if (FindFirstObjectByType<Light>() == null)
            {
                var lightGo = new GameObject("Key Light");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            }

            _stage = new GameObject("Stage").transform;
            _stage.position = new Vector3(2.2f, 0f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Podium";
            floor.transform.SetParent(_stage, false);
            floor.transform.localScale = new Vector3(5.5f, 0.08f, 2.6f);
            floor.GetComponent<Renderer>().material.color = new Color(0.16f, 0.17f, 0.2f);

            var prefab = Resources.Load<GameObject>("Models/PlayerFigure");
            for (int i = 0; i < 5; i++)
            {
                Transform fig;
                if (prefab != null)
                {
                    fig = Instantiate(prefab).transform;
                }
                else
                {
                    fig = BuildPrimitiveFigure().transform;
                }
                fig.SetParent(_stage, false);
                float x = (i - 2) * 1.0f;
                float z = Mathf.Abs(i - 2) * 0.35f;
                fig.localPosition = new Vector3(x, 0.08f, z);
                fig.localRotation = Quaternion.Euler(0f, 180f + (i - 2) * -12f, 0f);
                _figures.Add(fig);
                _tinted.AddRange(fig.GetComponentsInChildren<Renderer>());
            }
            SetTeamColor(new Color(0.85f, 0.55f, 0.15f));
        }

        private static GameObject BuildPrimitiveFigure()
        {
            var root = new GameObject("Figure");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            body.transform.localScale = new Vector3(0.55f, 0.75f, 0.4f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            head.transform.localScale = Vector3.one * 0.38f;
            return root;
        }

        public void SetTeamColor(Color color)
        {
            foreach (var r in _tinted)
            {
                if (r == null) continue;
                if (r.gameObject.name == "Podium") continue;
                r.material.color = color;
            }
        }

        private void Update()
        {
            if (_stage == null) return;
            for (int i = 0; i < _figures.Count; i++)
            {
                var f = _figures[i];
                float bob = Mathf.Sin(Time.time * 1.3f + i) * 0.02f;
                var p = f.localPosition;
                f.localPosition = new Vector3(p.x, 0.08f + bob, p.z);
            }
            _stage.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.2f) * 12f, 0f);
        }
    }
}
