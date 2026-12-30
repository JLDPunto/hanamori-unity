using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hanamori
{
    /// A VRoid character: skeleton, anime look, movements, face and places to attach things.
    [DefaultExecutionOrder(50)]
    public sealed class Vroid : MonoBehaviour
    {
        public float Height = 1.6f, HipsHeight = 1f;
        public string Current = "";
        public readonly Dictionary<string, Transform> Bones = new Dictionary<string, Transform>();
        public Gear.Fit Fit; // measured when the first piece of armour is put on
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<SkinnedMeshRenderer> Skins = new List<SkinnedMeshRenderer>();
        public float Pace = 1f;                // 0 while frozen
        public static float AllPace = 1f;      // slowed down during hit stops

        readonly Dictionary<string, Vector3> _rest = new Dictionary<string, Vector3>();
        readonly Dictionary<string, int> _shapes = new Dictionary<string, int>();
        SkinnedMeshRenderer _face;
        Mover _mover;
        float _blink = 2f, _exprT, _flash;
        string _expr = "";
        readonly Dictionary<string, List<GameObject>> _gear = new Dictionary<string, List<GameObject>>();
        readonly Dictionary<string, string> _worn = new Dictionary<string, string>();

        // the shapes of the built-in characters are shared between all copies of them
        sealed class Model { public Glb File; public Mesh Body, Face; public Matrix4x4[] Binds; public int[] Joints; public Texture2D Atlas; public float Hips, Height; }
        static readonly Dictionary<string, Model> Models = new Dictionary<string, Model>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { Models.Clear(); AllPace = 1f; }

        static Model Load(string id)
        {
            if (Models.TryGetValue(id, out var m)) return m;
            m = new Model { File = new Glb(Resources.Load<TextAsset>("chars/" + id).bytes), Atlas = Mats.Tex("chars/" + id + "_atlas") };
            var info = Json.Parse(Resources.Load<TextAsset>("chars/" + id + "_info").text);
            m.Hips = info["hips"].F(1f);
            m.Height = info["height"].F(1.6f);
            var skin = m.File.Doc["skins"][0];
            m.Joints = new int[skin["joints"].Count];
            for (int i = 0; i < m.Joints.Length; i++) m.Joints[i] = skin["joints"][i].Int();
            m.Binds = m.File.Matrices(skin["inverseBindMatrices"].Int());
            var nodes = m.File.Doc["nodes"];
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].Has("mesh")) continue;
                int mi = nodes[i]["mesh"].Int(), n = m.File.Doc["meshes"][mi]["primitives"].Count;
                var parts = new List<int>();
                for (int p = 0; p < n; p++) parts.Add(p);
                var me = m.File.BuildMesh(mi, parts);
                me.bindposes = m.Binds;
                if (n > 1) m.Face = me; else m.Body = me;
            }
            Models[id] = m;
            return m;
        }

        /// one of the characters that come with the game
        public static Vroid Create(string id, bool outline = true)
        {
            var m = Load(id);
            var v = new GameObject(id).AddComponent<Vroid>();
            var made = v.MakeNodes(m.File);
            var bones = new Transform[m.Joints.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = made[m.Joints[i]];
            var body = v.Paint(Mats.Make("Character"), m.Atlas);
            body.SetShaderPassEnabled("SRPDefaultUnlit", outline);
            var over = v.Paint(Mats.Make("CharacterOverlay"), m.Atlas);
            v.AddSkin(m.Body, bones, made[m.Joints[0]], body);
            v.AddSkin(m.Face, bones, made[m.Joints[0]], body, over);
            v.Finish(m.Hips, m.Height);
            return v;
        }

        /// builds the skeleton; returns one transform for every node of the file
        public Transform[] MakeNodes(Glb f)
        {
            var nodes = f.Doc["nodes"];
            var made = new Transform[nodes.Count];
            for (int i = 0; i < made.Length; i++) made[i] = new GameObject(nodes[i]["name"].Text("node")).transform;
            for (int i = 0; i < made.Length; i++)
                for (int c = 0; c < nodes[i]["children"].Count; c++)
                {
                    int k = nodes[i]["children"][c].Int(-1);
                    if (k >= 0 && k < made.Length && k != i && !made[i].IsChildOf(made[k])) made[k].SetParent(made[i], false);
                }
            for (int i = 0; i < made.Length; i++)
            {
                if (made[i].parent == null) made[i].SetParent(transform, false);
                f.Local(i, out var p, out var q, out var s);
                made[i].localPosition = p;
                made[i].localRotation = q;
                made[i].localScale = s;
                if (!Bones.ContainsKey(made[i].name)) Bones[made[i].name] = made[i];
            }
            return made;
        }

        public Material Paint(Material m, Texture2D atlas)
        {
            if (atlas != null) m.SetTexture("_MainTex", atlas);
            Materials.Add(m);
            return m;
        }

        public SkinnedMeshRenderer AddSkin(Mesh mesh, Transform[] bones, Transform root, params Material[] mats)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(transform, false);
            var r = g.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = root;
            r.sharedMaterials = mats;
            r.quality = SkinQuality.Bone4;
            r.updateWhenOffscreen = false;
            r.localBounds = new Bounds(Vector3.zero, new Vector3(3f, 3.4f, 3f));
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.skinnedMotionVectors = false;
            Skins.Add(r);
            if (mats.Length > 1 && mesh.blendShapeCount > 0) UseFace(r);
            return r;
        }

        void UseFace(SkinnedMeshRenderer r)
        {
            _face = r;
            r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var n in new[] { "blink", "angry", "joy", "hurt" })
            {
                int i = r.sharedMesh.GetBlendShapeIndex(n);
                if (i >= 0) _shapes[n] = i;
            }
        }

        public void Finish(float hips, float height)
        {
            HipsHeight = hips;
            Height = height;
            foreach (var b in Bones) _rest[b.Key] = transform.InverseTransformPoint(b.Value.position);
            _mover = new Mover(Bones, hips);
        }

        // -------------------------------------------------------------- movement
        public void Play(string name, float blend = 0.15f, float speed = 1f, bool restart = false)
        {
            if (Current == name && !restart && _mover.Playing) { _mover.SetSpeed(speed); return; }
            Current = name;
            _mover.Play(name, blend, speed);
        }

        public void Skip(float seconds) { _mover.Skip(seconds); }
        public static float Length(string name) { return Clips.Get(name).Length; }

        // -------------------------------------------------------------- look
        public void Param(string p, float v) { foreach (var m in Materials) if (m.HasProperty(p)) m.SetFloat(p, v); }
        public void Param(string p, Color v) { foreach (var m in Materials) if (m.HasProperty(p)) m.SetColor(p, v); }

        public void Flash() { Flash(new Color(1f, 0.95f, 0.9f)); }
        public void Flash(Color c) { Param("_FlashColor", c); _flash = 0.75f; }

        public void Express(string e, float t = 1f)
        {
            Shape(_expr, 0f);
            _expr = e;
            _exprT = t;
        }

        void Shape(string n, float v)
        {
            if (_face != null && _shapes.TryGetValue(n, out int i)) _face.SetBlendShapeWeight(i, v * 100f);
        }

        public void Show(bool yes) { if (gameObject.activeSelf != yes) gameObject.SetActive(yes); }

        // -------------------------------------------------------------- places on the body
        public Transform Bone(string b) { return Bones.TryGetValue(b, out var t) ? t : transform; }
        public Vector3 BonePos(string b) { return Bone(b).position; }
        /// where a bone is in the resting pose, in map directions (z points out of the character's back)
        public Vector3 RestPos(string b) { return _rest.TryGetValue(b, out var p) ? new Vector3(p.x, p.y, -p.z) : Vector3.zero; }

        /// puts a weapon model (pointing up) in the right hand; null for an empty hand
        public void Hold(Mesh weapon)
        {
            if (_weapon == null)
            {
                _weapon = Fx.Renderer("Weapon", weapon, Gear.Metal, Bone("RightHand"));
                _weapon.shadowCastingMode = ShadowCastingMode.On;
                _weapon.transform.localPosition = new Vector3(0.075f, -0.028f, 0.01f);
                _weapon.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            }
            _weapon.GetComponent<MeshFilter>().sharedMesh = weapon;
        }
        MeshRenderer _weapon;

        // -------------------------------------------------------------- armour
        /// changes the armour in a slot when it is not on already
        public void Wear(string slot, string model)
        {
            if (_worn.TryGetValue(slot, out var now) ? now == model : model == "") return;
            _worn[slot] = model;
            Gear.Dress(this, slot, model);
        }

        public void PutOn(string slot, GameObject g)
        {
            if (!_gear.TryGetValue(slot, out var l)) _gear[slot] = l = new List<GameObject>();
            l.Add(g);
        }

        public void TakeOff(string slot)
        {
            if (!_gear.TryGetValue(slot, out var l)) return;
            foreach (var g in l)
            {
                if (g == null) continue; // the whole character is going away
                Destroy(g.GetComponent<MeshFilter>().sharedMesh);
                Destroy(g);
            }
            l.Clear();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * AllPace;
            _mover.Tick(dt * Pace);
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 4f);
                Param("_Flash", _flash);
            }
            if (_expr != "")
            {
                _exprT -= dt;
                Shape(_expr, Mathf.Clamp01(_exprT * 6f));
                if (_exprT <= 0f) _expr = "";
                return;
            }
            _blink -= dt;
            if (_blink >= 0f) return;
            Shape("blink", 1f - Mathf.Abs(_blink + 0.08f) / 0.08f);
            if (_blink >= -0.16f) return;
            Shape("blink", 0f);
            _blink = Random.Range(1.5f, 5f);
        }

        void OnDestroy()
        {
            foreach (var m in Materials) Destroy(m);
            foreach (var s in _gear.Keys) TakeOff(s);
        }
    }
}
