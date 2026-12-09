// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Builds a Unity Humanoid avatar for Source models (ValveBiped and other common skeletons) so they work as
    /// VRChat avatars: maps the bones, turns the model to face +Z, and describes a T-pose to Unity without
    /// changing how the mesh looks.
    /// </summary>
    public static class SourceHumanoidBuilder
    {
        // Unity human bone name -> name endings to look for (first match wins, case-insensitive).
        private static readonly KeyValuePair<string, string[]>[] Map =
        {
            B("Hips", "Bip01_Pelvis", "Pelvis", "Hips", "mixamorig:Hips"),
            B("Spine", "Bip01_Spine", "Spine", "Spine01", "mixamorig:Spine"),
            B("Chest", "Bip01_Spine2", "Bip01_Spine1", "Chest", "Spine1", "Spine02", "mixamorig:Spine1"),
            B("UpperChest", "Bip01_Spine4", "UpperChest", "Spine2", "mixamorig:Spine2"),
            B("Neck", "Bip01_Neck1", "Bip01_Neck", "Neck", "mixamorig:Neck"),
            B("Head", "Bip01_Head1", "Bip01_Head", "Head", "mixamorig:Head"),
            B("LeftShoulder", "Bip01_L_Clavicle", "L_Clavicle", "LeftShoulder", "Shoulder.L", "Shoulder_L", "clavicle_l"),
            B("LeftUpperArm", "Bip01_L_UpperArm", "L_UpperArm", "LeftUpperArm", "LeftArm", "UpperArm.L", "UpperArm_L", "upperarm_l"),
            B("LeftLowerArm", "Bip01_L_Forearm", "L_Forearm", "LeftLowerArm", "LeftForeArm", "LowerArm.L", "Forearm_L", "lowerarm_l"),
            B("LeftHand", "Bip01_L_Hand", "L_Hand", "LeftHand", "Hand.L", "Hand_L", "hand_l"),
            B("RightShoulder", "Bip01_R_Clavicle", "R_Clavicle", "RightShoulder", "Shoulder.R", "Shoulder_R", "clavicle_r"),
            B("RightUpperArm", "Bip01_R_UpperArm", "R_UpperArm", "RightUpperArm", "RightArm", "UpperArm.R", "UpperArm_R", "upperarm_r"),
            B("RightLowerArm", "Bip01_R_Forearm", "R_Forearm", "RightLowerArm", "RightForeArm", "LowerArm.R", "Forearm_R", "lowerarm_r"),
            B("RightHand", "Bip01_R_Hand", "R_Hand", "RightHand", "Hand.R", "Hand_R", "hand_r"),
            B("LeftUpperLeg", "Bip01_L_Thigh", "L_Thigh", "LeftUpperLeg", "LeftUpLeg", "UpperLeg.L", "Thigh_L", "thigh_l"),
            B("LeftLowerLeg", "Bip01_L_Calf", "L_Calf", "LeftLowerLeg", "LeftLeg", "LowerLeg.L", "Calf_L", "calf_l"),
            B("LeftFoot", "Bip01_L_Foot", "L_Foot", "LeftFoot", "Foot.L", "Foot_L", "foot_l"),
            B("LeftToes", "Bip01_L_Toe0", "L_Toe0", "LeftToes", "LeftToeBase", "Toe.L", "Toe_L", "ball_l"),
            B("RightUpperLeg", "Bip01_R_Thigh", "R_Thigh", "RightUpperLeg", "RightUpLeg", "UpperLeg.R", "Thigh_R", "thigh_r"),
            B("RightLowerLeg", "Bip01_R_Calf", "R_Calf", "RightLowerLeg", "RightLeg", "LowerLeg.R", "Calf_R", "calf_r"),
            B("RightFoot", "Bip01_R_Foot", "R_Foot", "RightFoot", "Foot.R", "Foot_R", "foot_r"),
            B("RightToes", "Bip01_R_Toe0", "R_Toe0", "RightToes", "RightToeBase", "Toe.R", "Toe_R", "ball_r"),
            B("LeftEye", "LeftEye", "Eye_L", "Eye.L", "L_Eye"),
            B("RightEye", "RightEye", "Eye_R", "Eye.R", "R_Eye"),
            B("Left Thumb Proximal", "Bip01_L_Finger0"), B("Left Thumb Intermediate", "Bip01_L_Finger01"), B("Left Thumb Distal", "Bip01_L_Finger02"),
            B("Left Index Proximal", "Bip01_L_Finger1"), B("Left Index Intermediate", "Bip01_L_Finger11"), B("Left Index Distal", "Bip01_L_Finger12"),
            B("Left Middle Proximal", "Bip01_L_Finger2"), B("Left Middle Intermediate", "Bip01_L_Finger21"), B("Left Middle Distal", "Bip01_L_Finger22"),
            B("Left Ring Proximal", "Bip01_L_Finger3"), B("Left Ring Intermediate", "Bip01_L_Finger31"), B("Left Ring Distal", "Bip01_L_Finger32"),
            B("Left Little Proximal", "Bip01_L_Finger4"), B("Left Little Intermediate", "Bip01_L_Finger41"), B("Left Little Distal", "Bip01_L_Finger42"),
            B("Right Thumb Proximal", "Bip01_R_Finger0"), B("Right Thumb Intermediate", "Bip01_R_Finger01"), B("Right Thumb Distal", "Bip01_R_Finger02"),
            B("Right Index Proximal", "Bip01_R_Finger1"), B("Right Index Intermediate", "Bip01_R_Finger11"), B("Right Index Distal", "Bip01_R_Finger12"),
            B("Right Middle Proximal", "Bip01_R_Finger2"), B("Right Middle Intermediate", "Bip01_R_Finger21"), B("Right Middle Distal", "Bip01_R_Finger22"),
            B("Right Ring Proximal", "Bip01_R_Finger3"), B("Right Ring Intermediate", "Bip01_R_Finger31"), B("Right Ring Distal", "Bip01_R_Finger32"),
            B("Right Little Proximal", "Bip01_R_Finger4"), B("Right Little Intermediate", "Bip01_R_Finger41"), B("Right Little Distal", "Bip01_R_Finger42"),
        };

        private static readonly string[] Required =
        {
            "Hips", "Spine", "Head", "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot"
        };

        private static KeyValuePair<string, string[]> B(string human, params string[] names)
        {
            return new KeyValuePair<string, string[]>(human, names);
        }

        internal static void MakeSelectedHumanoid()
        {
            GameObject go = Selection.activeGameObject;
            if (go == null || !go.scene.IsValid()) { EditorUtility.DisplayDialog("Make Humanoid", "Select the model in the scene first.", "OK"); return; }
            GameObject root = go.transform.root.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(root, "Make Humanoid");
            string error;
            Avatar avatar = Build(root, true, true, out error);
            if (avatar == null) { EditorUtility.DisplayDialog("Make Humanoid", error, "OK"); return; }
            string folder = "Assets/SFMVRChat/Generated/Avatars";
            EnsureFolder(folder);
            AssetDatabase.CreateAsset(avatar, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + root.name + " Avatar.asset"));
            AssignAvatar(root, avatar);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Make Humanoid", "'" + root.name + "' now has a Humanoid Animator.\nAvatar saved in " + folder + ".", "OK");
        }

        internal static bool ValidateMakeSelectedHumanoid() { return Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid(); }

        public static void AssignAvatar(GameObject root, Avatar avatar)
        {
            Animator animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        /// <summary>Finds the human bones. Returns human name -> transform.</summary>
        public static Dictionary<string, Transform> FindBones(GameObject root)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            Dictionary<string, Transform> result = new Dictionary<string, Transform>();
            HashSet<Transform> used = new HashSet<Transform>();
            foreach (KeyValuePair<string, string[]> entry in Map)
            {
                foreach (string want in entry.Value)
                {
                    Transform t = all.FirstOrDefault(x => x != root.transform && !used.Contains(x) &&
                        (x.name.Equals(want, StringComparison.OrdinalIgnoreCase) ||
                         x.name.EndsWith("." + want, StringComparison.OrdinalIgnoreCase) ||
                         x.name.EndsWith(":" + want, StringComparison.OrdinalIgnoreCase) ||
                         (want.Contains("Bip01") && x.name.EndsWith(want, StringComparison.OrdinalIgnoreCase))));
                    if (t == null) continue;
                    result[entry.Key] = t;
                    used.Add(t);
                    break;
                }
            }
            // Some Source skeletons have the spine and pelvis side by side under a root bone (e.g. Bip01).
            Transform hips = SuggestHips(root, result);
            if (hips != null) result["Hips"] = hips;

            // Optional bones must sit between their neighbours in the hierarchy or Unity rejects the avatar.
            DropIfNotBetween(result, "UpperChest", "Chest", "Neck");
            DropIfNotBetween(result, "Chest", "Spine", "Neck");
            return result;
        }

        /// <summary>
        /// Unity needs Spine and both legs INSIDE Hips. When the mapped Hips does not contain them, returns the
        /// closest bone that does (their common parent); otherwise null.
        /// </summary>
        public static Transform SuggestHips(GameObject root, Dictionary<string, Transform> bones)
        {
            Transform hips;
            if (!bones.TryGetValue("Hips", out hips) || hips == null) return null;
            List<Transform> under = new List<Transform>();
            foreach (string n in new[] { "Spine", "LeftUpperLeg", "RightUpperLeg" })
            {
                Transform t;
                if (bones.TryGetValue(n, out t) && t != null) under.Add(t);
            }
            if (under.All(t => t != hips && t.IsChildOf(hips))) return null;
            // walk up from the pelvis; skip the container object directly under the model root ("Skeleton")
            for (Transform c = hips.parent; c != null && c != root.transform && c.parent != root.transform; c = c.parent)
                if (under.All(t => t != c && t.IsChildOf(c)) && !bones.Values.Contains(c)) return c;
            return null;
        }

        /// <summary>Every mapped bone must be inside the nearest mapped bone above it (Unity's rule). Null when fine.</summary>
        public static string CheckHierarchy(Dictionary<string, Transform> bones)
        {
            string[] names = HumanTrait.BoneName;
            foreach (KeyValuePair<string, Transform> kv in bones)
            {
                if (kv.Value == null) continue;
                int index = Array.IndexOf(names, kv.Key);
                if (index < 0) continue;
                int parent = HumanTrait.GetParentBone(index);
                Transform parentT = null;
                while (parent >= 0)
                {
                    if (bones.TryGetValue(names[parent], out parentT) && parentT != null) break;
                    parentT = null;
                    parent = HumanTrait.GetParentBone(parent);
                }
                if (parentT == null) continue;
                if (kv.Value == parentT || !kv.Value.IsChildOf(parentT))
                    return "'" + kv.Value.name + "' (" + kv.Key + ") must be inside '" + parentT.name + "' (" + names[parent] +
                           ") in the Hierarchy, but it is not." + (names[parent] == "Hips" ? " Use 'Fix Hips' to pick a bone that contains the spine and legs." : " Map a different bone or leave it empty.");
            }
            return null;
        }

        private static void DropIfNotBetween(Dictionary<string, Transform> map, string bone, string below, string above)
        {
            Transform t, lo, hi;
            if (!map.TryGetValue(bone, out t)) return;
            bool ok = map.TryGetValue(below, out lo) && t.IsChildOf(lo) && t != lo;
            if (ok && map.TryGetValue(above, out hi)) ok = hi.IsChildOf(t);
            if (!ok) map.Remove(bone);
        }

        /// <summary>
        /// Builds the humanoid Avatar for <paramref name="root"/>. When <paramref name="faceForward"/> is set and the
        /// character does not face +Z, the root's children are rotated so it does (Unity Humanoid requires it).
        /// </summary>
        public static Avatar Build(GameObject root, bool tPose, bool faceForward, out string error)
        {
            return Build(root, FindBones(root), new HumanoidSettings { tPose = tPose, faceForward = faceForward }, out error);
        }

        /// <summary>Muscle settings shown in the Humanoid Rig Editor (same meaning as Unity's Configure Avatar).</summary>
        [Serializable]
        public sealed class HumanoidSettings
        {
            public bool tPose = true;
            public bool faceForward = true;
            public float upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f;
            public float armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f;
            public bool translationDoF;
        }

        public static string[] RequiredBones { get { return Required; } }

        /// <summary>Checks a bone map. Returns null when Unity should accept it.</summary>
        public static string Validate(GameObject root, Dictionary<string, Transform> bones)
        {
            string[] missing = Required.Where(r => !bones.ContainsKey(r) || bones[r] == null).ToArray();
            if (missing.Length > 0) return "Missing required bones: " + string.Join(", ", missing) + ".";
            foreach (KeyValuePair<string, Transform> kv in bones)
                if (kv.Value != null && !kv.Value.IsChildOf(root.transform)) return kv.Key + " is not inside the model.";
            List<Transform> used = bones.Values.Where(t => t != null).ToList();
            Transform twice = used.GroupBy(t => t).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (twice != null) return "'" + twice.name + "' is used for more than one bone.";
            string tree = CheckHierarchy(bones);
            if (tree != null) return tree;
            HashSet<string> names = new HashSet<string>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t != root.transform && !names.Add(t.name) && used.Any(u => u.name == t.name))
                    return "Two objects are called '" + t.name + "'. Humanoid bones need unique names - rename one.";
            return null;
        }

        public static Avatar Build(GameObject root, Dictionary<string, Transform> bones, HumanoidSettings settings, out string error)
        {
            settings = settings ?? new HumanoidSettings();
            bones = bones.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value);
            error = Validate(root, bones);
            if (error != null) return null;

            if (settings.faceForward) FaceForward(root.transform, bones);

            // Remember the pose, describe a T-pose to Unity, then put everything back.
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            Dictionary<Transform, Quaternion> saved = all.ToDictionary(t => t, t => t.localRotation);
            // Some models have a bone with the model's own name (e.g. "titan_cameraman"); Unity matches bones by
            // name, so the root is renamed while the avatar is built.
            string rootName = root.name;
            if (all.Any(t => t != root.transform && t.name == rootName)) root.name = rootName + " (Model)";
            try
            {
                if (settings.tPose) ApplyTPose(root.transform, bones);
                HumanDescription description = Describe(root, bones, settings);
                Avatar avatar = AvatarBuilder.BuildHumanAvatar(root, description);
                avatar.name = root.name + " Avatar";
                if (!avatar.isValid || !avatar.isHuman)
                {
                    error = "Unity could not build a humanoid from this skeleton (check the Console for details).";
                    UnityEngine.Object.DestroyImmediate(avatar);
                    return null;
                }
                return avatar;
            }
            finally
            {
                foreach (KeyValuePair<Transform, Quaternion> kv in saved)
                    if (kv.Key != null) kv.Key.localRotation = kv.Value;
                root.name = rootName;
            }
        }

        /// <summary>True when the model already faces the root's +Z (within a few degrees).</summary>
        public static bool FacesForward(Transform root, Dictionary<string, Transform> bones)
        {
            Transform head, hips, l, r;
            if (!bones.TryGetValue("Head", out head) || !bones.TryGetValue("Hips", out hips) ||
                !bones.TryGetValue("LeftUpperArm", out l) || !bones.TryGetValue("RightUpperArm", out r) || !head || !hips || !l || !r) return true;
            Vector3 up = root.InverseTransformPoint(head.position) - root.InverseTransformPoint(hips.position);
            Vector3 right = root.InverseTransformPoint(r.position) - root.InverseTransformPoint(l.position);
            Vector3 forward = Vector3.Cross(right, up);
            return Vector3.Angle(up, Vector3.up) < 10f && Vector3.Angle(new Vector3(forward.x, 0f, forward.z), Vector3.forward) < 10f;
        }

        public static void FaceForward(Transform root, Dictionary<string, Transform> bones)
        {
            Vector3 up = root.InverseTransformPoint(bones["Head"].position) - root.InverseTransformPoint(bones["Hips"].position);
            Vector3 right = root.InverseTransformPoint(bones["RightUpperArm"].position) - root.InverseTransformPoint(bones["LeftUpperArm"].position);
            if (up.sqrMagnitude < 1e-8f || right.sqrMagnitude < 1e-8f) return;
            Quaternion fixUp = Quaternion.FromToRotation(up.normalized, Vector3.up);
            Vector3 forward = Vector3.Cross(fixUp * right, Vector3.up);
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-8f) return;
            Quaternion fixYaw = Quaternion.FromToRotation(forward.normalized, Vector3.forward);
            Quaternion q = fixYaw * fixUp;
            if (Quaternion.Angle(q, Quaternion.identity) < 1f) return;
            foreach (Transform child in root)
            {
                child.localPosition = q * child.localPosition;
                child.localRotation = q * child.localRotation;
            }
        }

        public static void ApplyTPose(Transform root, Dictionary<string, Transform> b)
        {
            Vector3 right = root.right, down = -root.up;
            AlignChain(b, -right, "LeftUpperArm", "LeftLowerArm", "LeftHand", "Left Middle Proximal");
            AlignChain(b, right, "RightUpperArm", "RightLowerArm", "RightHand", "Right Middle Proximal");
            AlignChain(b, down, "LeftUpperLeg", "LeftLowerLeg", "LeftFoot");
            AlignChain(b, down, "RightUpperLeg", "RightLowerLeg", "RightFoot");
            // straight fingers along the arm (thumbs are left alone; they point forward in a T-pose)
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
            {
                AlignChain(b, -right, "Left " + finger + " Proximal", "Left " + finger + " Intermediate", "Left " + finger + " Distal");
                AlignChain(b, right, "Right " + finger + " Proximal", "Right " + finger + " Intermediate", "Right " + finger + " Distal");
            }
        }

        /// <summary>
        /// Makes the CURRENT pose the meshes' rest pose: every skinned vertex is moved to where it is drawn now and
        /// the bind poses are rebuilt, so the model stays in this pose with no animation (like an FBX exported in
        /// T-pose). Blend shapes keep working. New meshes are saved in <paramref name="folder"/>.
        /// </summary>
        public static int RebindToCurrentPose(GameObject root, string folder)
        {
            EnsureFolder(folder);
            int count = 0;
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh src = smr.sharedMesh;
                Transform[] boneList = smr.bones;
                if (src == null || boneList == null || boneList.Length == 0) continue;
                Matrix4x4[] bind = src.bindposes;
                if (bind.Length == 0) continue;

                Matrix4x4 toLocal = smr.transform.worldToLocalMatrix;
                Matrix4x4[] skin = new Matrix4x4[bind.Length];
                for (int i = 0; i < bind.Length; i++)
                {
                    Transform t = i < boneList.Length && boneList[i] != null ? boneList[i] : smr.transform;
                    skin[i] = toLocal * t.localToWorldMatrix * bind[i];
                }

                Vector3[] v = src.vertices, n = src.normals;
                Vector4[] tan = src.tangents;
                byte[] per = src.GetBonesPerVertex().ToArray();
                BoneWeight1[] w = src.GetAllBoneWeights().ToArray();
                int start = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    int c = i < per.Length ? per[i] : 0;
                    if (c == 0) continue;
                    Matrix4x4 m = new Matrix4x4();
                    for (int k = 0; k < c; k++)
                    {
                        BoneWeight1 bw = w[start + k];
                        if (bw.boneIndex < 0 || bw.boneIndex >= skin.Length) continue;
                        Matrix4x4 s = skin[bw.boneIndex];
                        for (int e = 0; e < 16; e++) m[e] += s[e] * bw.weight;
                    }
                    start += c;
                    v[i] = m.MultiplyPoint3x4(v[i]);
                    if (n.Length == v.Length) n[i] = m.MultiplyVector(n[i]).normalized;
                    if (tan.Length == v.Length)
                    {
                        Vector3 t3 = m.MultiplyVector(new Vector3(tan[i].x, tan[i].y, tan[i].z)).normalized;
                        tan[i] = new Vector4(t3.x, t3.y, t3.z, tan[i].w);
                    }
                }

                Mesh mesh = UnityEngine.Object.Instantiate(src);
                mesh.name = src.name + "_TPose";
                mesh.vertices = v;
                if (n.Length == v.Length) mesh.normals = n;
                if (tan.Length == v.Length) mesh.tangents = tan;
                Matrix4x4[] newBind = new Matrix4x4[bind.Length];
                for (int i = 0; i < bind.Length; i++)
                {
                    Transform t = i < boneList.Length && boneList[i] != null ? boneList[i] : smr.transform;
                    newBind[i] = t.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                }
                mesh.bindposes = newBind;
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + mesh.name + ".asset"));
                Undo.RecordObject(smr, "Rebind to T-pose");
                smr.sharedMesh = mesh;
                count++;
            }
            AssetDatabase.SaveAssets();
            return count;
        }

        private static void AlignChain(Dictionary<string, Transform> b, Vector3 direction, params string[] chain)
        {
            for (int i = 0; i + 1 < chain.Length; i++)
            {
                Transform bone, next;
                if (!b.TryGetValue(chain[i], out bone) || !b.TryGetValue(chain[i + 1], out next)) return;
                Vector3 current = next.position - bone.position;
                if (current.sqrMagnitude < 1e-10f) continue;
                bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
            }
        }

        private static HumanDescription Describe(GameObject root, Dictionary<string, Transform> bones, HumanoidSettings s)
        {
            // Skeleton: the root, every ancestor of a human bone and every bone under the skeleton - unique names only.
            HashSet<Transform> include = new HashSet<Transform> { root.transform };
            foreach (Transform t in bones.Values)
                for (Transform p = t; p != null && p != root.transform; p = p.parent) include.Add(p);
            Transform hips = bones["Hips"];
            Transform skeletonTop = hips;
            while (skeletonTop.parent != null && skeletonTop.parent != root.transform) skeletonTop = skeletonTop.parent;
            foreach (Transform t in skeletonTop.GetComponentsInChildren<Transform>(true)) include.Add(t);

            HashSet<string> names = new HashSet<string>();
            List<SkeletonBone> skeleton = new List<SkeletonBone>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!include.Contains(t) || !names.Add(t.name)) continue;
                // The root's own scene transform is NOT part of the rig (an FBX avatar stores identity here).
                // Storing it - e.g. a 2.4x scale - makes Unity apply it twice and the body floats upward.
                bool isRoot = t == root.transform;
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = isRoot ? Vector3.zero : t.localPosition,
                    rotation = isRoot ? Quaternion.identity : t.localRotation,
                    scale = isRoot ? Vector3.one : t.localScale
                });
            }

            List<HumanBone> human = new List<HumanBone>();
            foreach (KeyValuePair<string, Transform> kv in bones)
            {
                HumanBone hb = new HumanBone { humanName = kv.Key, boneName = kv.Value.name };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }

            return new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = s.upperArmTwist,
                lowerArmTwist = s.lowerArmTwist,
                upperLegTwist = s.upperLegTwist,
                lowerLegTwist = s.lowerLegTwist,
                armStretch = s.armStretch,
                legStretch = s.legStretch,
                feetSpacing = s.feetSpacing,
                hasTranslationDoF = s.translationDoF
            };
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
