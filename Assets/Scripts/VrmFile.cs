using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Hanamori
{
    /// Loads a .vrm made in VRoid Studio (VRM 0.x or 1.0) while the game is running.
    public static class VrmFile
    {
        static string Saved { get { return Path.Combine(Application.persistentDataPath, "hero.vrm"); } }
        static string Fresh { get { return Path.Combine(Application.persistentDataPath, "new.vrm"); } }

        /// opens the phone's file picker. It does not know .vrm files, so it shows every file and Build checks the choice.
        public static void Choose()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var picker = new AndroidJavaClass("app.hanamori.picker.FilePicker"))
                    picker.CallStatic("open", activity, Game.Me.gameObject.name, "OnVrmPicked", Fresh);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Game.Me.Hud.TitleNote("The file picker could not be opened.");
            }
#elif UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Choose a .vrm", "", "vrm");
            if (path == "") return;
            File.Copy(path, Fresh, true);
            Picked("ok");
#else
            Game.Me.Hud.TitleNote("Your own VRoid can be loaded in the Android app.");
#endif
        }

        public static void Picked(string result)
        {
            if (result == "cancel" || !Game.Me.Title) return;
            if (result != "ok") { Game.Me.Hud.TitleNote("That file could not be read."); return; }
            Game.Me.Hud.TitleNote("Loading your character...");
            Game.Me.StartCoroutine(Take());
        }

        static IEnumerator Take()
        {
            yield return null; // shows the message first
            yield return null;
            string problem = "";
            Vroid v = null;
            try
            {
                v = Build(File.ReadAllBytes(Fresh));
                File.Copy(Fresh, Saved, true);
            }
            catch (Glb.BadFile e) { problem = e.Message; }
            catch (Exception e) { Debug.LogException(e); problem = "That .vrm file could not be opened."; }
            try { File.Delete(Fresh); } catch (IOException) { }
            Game.Me.Hud.TitleNote(problem);
            if (v != null) Game.Me.UseCustom(v);
        }

        public static Vroid LoadSaved()
        {
            try { return File.Exists(Saved) ? Build(File.ReadAllBytes(Saved)) : null; }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        static Exception Bad(string sentence) { return new Glb.BadFile(sentence); }

        /// throws a BadFile with a sentence for the player when something is wrong
        public static Vroid Build(byte[] b)
        {
            if (b.Length < 20 || b[0] != 'g' || b[1] != 'l' || b[2] != 'T' || b[3] != 'F') throw Bad("That is not a .vrm file. In VRoid Studio, use Export as VRM.");
            if (b.Length > 70 * 1024 * 1024) throw Bad("That file is over 70 MB. Export it with smaller textures and try again.");
            Glb f;
            try { f = new Glb(b); }
            catch (Exception) { throw Bad("That .vrm file could not be opened."); }
            bool one;
            var names = Humanoid(f, out one);
            if (!names.ContainsValue("Hips") || !names.ContainsValue("Head")) throw Bad("The skeleton in that file is incomplete.");
            var v = new GameObject("Your VRoid").AddComponent<Vroid>();
            try { Fill(v, f, names, one); }
            catch (Exception)
            {
                UnityEngine.Object.Destroy(v.gameObject);
                throw;
            }
            return v;
        }

        /// node number and the name of the body part
        static Dictionary<int, string> Humanoid(Glb f, out bool one)
        {
            var ext = f.Doc["extensions"];
            var names = new Dictionary<int, string>();
            one = ext.Has("VRMC_vrm");
            if (one)
            {
                var hb = ext["VRMC_vrm"]["humanoid"]["humanBones"];
                foreach (var k in hb.Keys) names[hb[k]["node"].Int(-1)] = Name(k, false);
            }
            else if (ext.Has("VRM"))
            {
                var hb = ext["VRM"]["humanoid"]["humanBones"];
                for (int i = 0; i < hb.Count; i++) names[hb[i]["node"].Int(-1)] = Name(hb[i]["bone"].Text("x"), true);
            }
            else throw Bad("That model has no VRM skeleton. Export it from VRoid Studio as VRM.");
            return names;
        }

        static string Name(string k, bool old)
        {
            string n = char.ToUpperInvariant(k[0]) + k.Substring(1);
            return old ? n.Replace("ThumbProximal", "ThumbMetacarpal").Replace("ThumbIntermediate", "ThumbProximal") : n;
        }

        static void Fill(Vroid v, Glb f, Dictionary<int, string> names, bool one)
        {
            var made = v.MakeNodes(f);
            // Every VRoid gets the same resting pose: unturned bones, facing forward, so all animations fit.
            // Files of version 1.0 look the other way.
            var turn = one ? Matrix4x4.Rotate(Quaternion.Euler(0, 180f, 0)) : Matrix4x4.identity;
            var old = new Matrix4x4[made.Length];
            var place = new Vector3[made.Length];
            for (int i = 0; i < made.Length; i++)
            {
                old[i] = made[i].localToWorldMatrix;
                place[i] = turn.MultiplyPoint3x4(made[i].position);
            }
            // parents first, because moving a parent moves its children
            var order = new List<int>();
            for (int i = 0; i < made.Length; i++) order.Add(i);
            order.Sort((a, c) => Depth(made[a]).CompareTo(Depth(made[c])));
            foreach (int i in order)
            {
                made[i].localScale = Vector3.one;
                made[i].rotation = Quaternion.identity;
                made[i].position = place[i];
            }
            v.Bones.Clear();
            for (int i = 0; i < made.Length; i++)
            {
                if (names.TryGetValue(i, out string n)) made[i].name = n;
                else if (names.ContainsValue(made[i].name)) made[i].name += " (extra)";
                v.Bones[made[i].name] = made[i];
            }
            var nodes = f.Doc["nodes"];
            var seen = new Dictionary<int, Texture2D>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].Has("mesh") || !nodes[i].Has("skin")) continue;
                var skin = f.Doc["skins"][nodes[i]["skin"].Int()];
                int count = skin["joints"].Count;
                var binds = f.Matrices(skin["inverseBindMatrices"].Int());
                var bones = new Transform[count];
                for (int q = 0; q < count; q++)
                {
                    int j = skin["joints"][q].Int(-1);
                    if (j < 0 || j >= made.Length) throw Bad("The skeleton in that file is incomplete.");
                    bones[q] = made[j];
                    binds[q] = Matrix4x4.Translate(-place[j]) * turn * old[j] * binds[q];
                }
                AddMesh(v, f, nodes[i]["mesh"].Int(), bones, binds, seen);
            }
            if (v.Skins.Count == 0) throw Bad("That model has no body.");
            v.Finish(v.Bones["Hips"].position.y, v.Bones["Head"].position.y + 0.24f);
        }

        static int Depth(Transform t) { int n = 0; while ((t = t.parent) != null) n++; return n; }

        static string Shape(string n)
        {
            return n.EndsWith("Fcl_EYE_Close") ? "blink" : n.EndsWith("Fcl_ALL_Angry") ? "angry" : n.EndsWith("Fcl_ALL_Joy") ? "joy" : n.EndsWith("Fcl_ALL_Sorrow") ? "hurt" : null;
        }

        static void AddMesh(Vroid v, Glb f, int mesh, Transform[] bones, Matrix4x4[] binds, Dictionary<int, Texture2D> seen)
        {
            var prims = f.Doc["meshes"][mesh]["primitives"];
            var parts = new List<int>();
            for (int p = 0; p < prims.Count; p++) parts.Add(p);
            if (parts.Count == 0) return;
            var me = f.BuildMesh(mesh, parts, Shape);
            me.bindposes = binds;
            // VRoid hair can be 40 separate pieces with one material: join them so it is drawn in one go
            var groups = new List<int>();
            var tris = new List<List<int>>();
            for (int p = 0; p < parts.Count; p++)
            {
                int m = prims[p]["material"].Int(-1), g = groups.IndexOf(m);
                if (g < 0) { g = groups.Count; groups.Add(m); tris.Add(new List<int>()); }
                tris[g].AddRange(me.GetTriangles(p));
            }
            if (groups.Count < parts.Count)
            {
                me.subMeshCount = groups.Count;
                for (int g = 0; g < groups.Count; g++) me.SetTriangles(tris[g], g);
            }
            var mats = new Material[groups.Count];
            for (int g = 0; g < mats.Length; g++) mats[g] = Paint(v, f, groups[g], seen);
            v.AddSkin(me, bones, v.Bones["Hips"], mats);
        }

        static Material Paint(Vroid v, Glb f, int index, Dictionary<int, Texture2D> seen)
        {
            var m = f.Doc["materials"][index];
            string n = m["name"].Text().ToLowerInvariant();
            bool eye = n.Contains("eye") || n.Contains("brow") || n.Contains("lash"), hair = n.Contains("hair");
            bool over = eye && m["alphaMode"].Text() == "BLEND";
            var pbr = m["pbrMetallicRoughness"];
            var mat = v.Paint(Mats.Make(over ? "CharacterOverlay" : "Character"), Picture(f, pbr["baseColorTexture"]["index"].Int(-1), seen));
            var c = pbr["baseColorFactor"];
            if (c.Count == 4) mat.SetColor("_BaseTint", new Color(c[0].F(), c[1].F(), c[2].F(), c[3].F()).gamma);
            if (over)
            {
                if (n.Contains("highlight")) mat.renderQueue++;
                return mat;
            }
            mat.SetFloat("_Kind", eye ? 3f : hair ? 2f : n.Contains("skin") || n.Contains("face") || n.Contains("body") ? 0f : 1f);
            mat.SetShaderPassEnabled("SRPDefaultUnlit", !eye && !n.Contains("mouth"));
            return mat;
        }

        /// base colours only, at most 1024 pixels wide: phones run out of memory on everything VRoid Studio exports
        static Texture2D Picture(Glb f, int texture, Dictionary<int, Texture2D> seen)
        {
            if (texture < 0) return null;
            int image = f.Doc["textures"][texture]["source"].Int(-1);
            if (image < 0) return null;
            if (seen.TryGetValue(image, out var done)) return done;
            var big = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            int view = f.Doc["images"][image]["bufferView"].Int(-1);
            if (view < 0 || !big.LoadImage(f.View(view))) { UnityEngine.Object.Destroy(big); return seen[image] = null; }
            int most = Mathf.Max(big.width, big.height), w = big.width, h = big.height;
            if (most > 1024) { w = Mathf.Max(1, w * 1024 / most); h = Mathf.Max(1, h * 1024 / most); }
            var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var before = RenderTexture.active;
            Graphics.Blit(big, small);
            RenderTexture.active = small;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Your VRoid", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply(true, true);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            UnityEngine.Object.Destroy(big);
            return seen[image] = t;
        }
    }
}
