// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
#if UNITY_2020_2_OR_NEWER
using UnityEditor.AssetImporters;
#else
using UnityEditor.Experimental.AssetImporters;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// Unity-native importer for Source 1 StudioMDL versions 44-49, VVD v4 and VTX v7 where compatible.
    /// The imported asset is a GameObject hierarchy with meshes, skinning and bodygroup variants.
    /// </summary>
    [ScriptedImporter(19, "mdl")] // 19: models never vanish far away or up close (last LOD always drawn, roomier skinned bounds); 18: rest pose by default (poseFromFirstSequence); 17: eye bind frames in UV5-7 (skin-aware EyeRefract); 16: per-file VTX layout detection (27 vs 35-byte strips); 15: poseToBone bind poses + sorted weights
    public sealed class SourceMdlScriptedImporter : ScriptedImporter
    {
        [Header("Import Quality")]
        [SerializeField, Min(0.0001f)]
        private float sourceUnitScale = 0.01f;
        [SerializeField] private bool importAllLods = true;
        [SerializeField] private bool importBodygroupVariants = true;
        [SerializeField] private bool importAnimations = true;
        // Off (default): the skeleton stays in the model's rest pose (usually the A/T-pose), the same pose the
        // SFM Studio model library preview shows. On: pose it in frame 0 of the first sequence instead (often
        // an idle, e.g. watchmanofdoom_new). Renamed from useSfmDefaultPose so older .meta files drop the old
        // "on" value and come in at rest like their preview.
        [SerializeField] private bool poseFromFirstSequence = false;
        [SerializeField] private bool importFlexes = true;
        [SerializeField] private bool optimizeMeshes = true;
        [SerializeField] private bool importSourceEyes = true;
        [SerializeField] private bool eyesLookAtCamera = true;
        // The old Eye Controls / Eyes / Eye Material Controls objects and their four rig components.
        // Off by default: the SFM Eye Rig (Tools > SFM > Eyes) replaces them.
        [SerializeField] private bool importLegacyEyeControls = false;
        // Humanoid Animator + Avatar for VRChat / Mecanim. Off by default because it turns the model to face +Z.
        [SerializeField] private bool createHumanoid = false;
        [SerializeField] private bool humanoidTPose = true;

        public override void OnImportAsset(AssetImportContext context)
        {
            try
            {
                string directory = Path.GetDirectoryName(context.assetPath) ?? "Assets";
                string stem = Path.GetFileNameWithoutExtension(context.assetPath);
                string vvdPath = Path.Combine(directory, stem + ".vvd").Replace('\\', '/');
                string vtxPath = FindVtxFile(directory, stem);
                string aniPath = Path.Combine(directory, stem + ".ani").Replace('\\', '/');
                string phyPath = Path.Combine(directory, stem + ".phy").Replace('\\', '/');

                if (!File.Exists(vvdPath))
                    throw new InvalidDataException("The matching " + stem + ".vvd file is missing next to the MDL.");
                if (!File.Exists(vtxPath))
                    throw new InvalidDataException("No matching VTX file was found next to the MDL. Supported names: .dx90.vtx, .dx80.vtx, .dx11.vtx, .sw.vtx, .360.vtx, or .vtx.");

                context.DependsOnSourceAsset(vvdPath);
                context.DependsOnSourceAsset(vtxPath);
                if (File.Exists(aniPath))
                    context.DependsOnSourceAsset(aniPath);
                if (File.Exists(phyPath))
                    context.DependsOnSourceAsset(phyPath);

                SourceModel model = SourceModel.Read(context.assetPath, vvdPath, vtxPath, File.Exists(aniPath) ? aniPath : null);
                float scale = Mathf.Max(0.0001f, sourceUnitScale);
                GameObject root = new GameObject(model.Name);
                root.name = model.Name;

                Material[] materials = CreateMaterials(context, model.MaterialNames, model.TextureDirectories);
                Transform[] bones = CreateSkeleton(root.transform, model.Bones, scale);
                Transform rootBone = FindRootBone(bones, model.Bones);
                List<SkinnedMeshRenderer> flexRenderers = new List<SkinnedMeshRenderer>();
                List<SourceBodygroupController.Group> bodygroups = new List<SourceBodygroupController.Group>();

                int createdMeshCount = 0;
                for (int bodyPartIndex = 0; bodyPartIndex < model.BodyParts.Count; bodyPartIndex++)
                {
                    SourceBodyPart bodyPart = model.BodyParts[bodyPartIndex];
                    SourceVtxBodyPart vtxBodyPart = model.VtxBodyParts[bodyPartIndex];
                    GameObject groupObject = new GameObject(string.IsNullOrEmpty(bodyPart.Name) ? "BodyPart_" + bodyPartIndex : bodyPart.Name);
                    groupObject.transform.SetParent(root.transform, false);

                    List<GameObject> variants = new List<GameObject>();
                    int modelCount = Math.Min(bodyPart.Models.Count, vtxBodyPart.Models.Count);
                    for (int modelIndex = 0; modelIndex < modelCount; modelIndex++)
                    {
                        SourceMdlModel mdlModel = bodyPart.Models[modelIndex];
                        SourceVtxModel vtxModel = vtxBodyPart.Models[modelIndex];
                        if (mdlModel.VertexCount <= 0 || vtxModel.LodMeshes.Count == 0)
                        {
                            // A "blank" choice. Keep it as an empty variant so variant numbers match
                            // Source's and the default (choice 0) shows nothing, as in SFM, instead of
                            // the next real part (e.g. a weapon) taking its place.
                            GameObject blank = new GameObject(string.IsNullOrEmpty(mdlModel.Name) ? "blank" : mdlModel.Name);
                            blank.transform.SetParent(groupObject.transform, false);
                            variants.Add(blank);
                            continue;
                        }

                        string variantName = string.IsNullOrEmpty(mdlModel.Name) ? "Model_" + modelIndex : mdlModel.Name;
                        GameObject variant = new GameObject(variantName);
                        variant.transform.SetParent(groupObject.transform, false);
                        variants.Add(variant);

                        int lodCount = importAllLods ? vtxModel.LodMeshes.Count : Math.Min(1, vtxModel.LodMeshes.Count);
                        List<Renderer> lodRenderers = new List<Renderer>();

                        for (int lodIndex = 0; lodIndex < lodCount; lodIndex++)
                        {
                            BuiltMesh built = BuildMesh(mdlModel, vtxModel.LodMeshes[lodIndex],
                                model.Vertices, importFlexes ? model.FlexDescriptors : new List<string>(),
                                model.Bones.Count, scale, importSourceEyes ? model.EyeDefinitions : null);
                            if (built.Mesh == null || built.TriangleCount == 0)
                                continue;

                            string lodName = lodIndex == 0 ? variantName : variantName + "_LOD" + lodIndex;
                            GameObject lodObject = lodIndex == 0 ? variant : new GameObject(lodName);
                            if (lodIndex != 0)
                                lodObject.transform.SetParent(variant.transform, false);

                            string meshAssetKey = "mesh_" + createdMeshCount++;
                            built.Mesh.name = model.Name + "_" + bodyPartIndex + "_" + modelIndex + "_LOD" + lodIndex;
                            if (optimizeMeshes)
                                MeshUtility.Optimize(built.Mesh);
                            context.AddObjectToAsset(meshAssetKey, built.Mesh);

                            Renderer renderer;
                            if (bones.Length > 0 || built.Mesh.blendShapeCount > 0)
                            {
                                SkinnedMeshRenderer skinned = lodObject.GetComponent<SkinnedMeshRenderer>();
                                if (skinned == null) skinned = lodObject.AddComponent<SkinnedMeshRenderer>();
                                skinned.sharedMesh = built.Mesh;
                                skinned.sharedMaterials = ResolveMaterials(built.MaterialIndices, materials);
                                skinned.bones = bones;
                                skinned.rootBone = rootBone;
                                // Posed arms and big flexes reach outside the rest-pose box; too tight a box makes the
                                // model disappear while part of it is still on screen.
                                Bounds roomy = built.Mesh.bounds;
                                roomy.extents = roomy.extents * 1.5f + Vector3.one * roomy.extents.magnitude * 0.25f;
                                built.Mesh.bounds = roomy;
                                if (bones.Length > 0)
                                    built.Mesh.bindposes = CreateBindPoses(bones, model.Bones, lodObject.transform, scale);
                                if (built.Mesh.blendShapeCount > 0)
                                    flexRenderers.Add(skinned);
                                renderer = skinned;
                            }
                            else
                            {
                                MeshFilter filter = lodObject.GetComponent<MeshFilter>();
                                if (filter == null) filter = lodObject.AddComponent<MeshFilter>();
                                filter.sharedMesh = built.Mesh;
                                MeshRenderer meshRenderer = lodObject.GetComponent<MeshRenderer>();
                                if (meshRenderer == null) meshRenderer = lodObject.AddComponent<MeshRenderer>();
                                meshRenderer.sharedMaterials = ResolveMaterials(built.MaterialIndices, materials);
                                renderer = meshRenderer;
                            }

                            if (importSourceEyes && model.EyeDefinitions.Count > 0)
                            {
                                int eyeVertexCount = CountEyeVertices(built.Mesh);
                                if (eyeVertexCount > 0)
                                {
                                    SourceEyeRenderer marker = renderer.GetComponent<SourceEyeRenderer>();
                                    if (marker == null)
                                        marker = renderer.gameObject.AddComponent<SourceEyeRenderer>();
                                    marker.Configure(model.EyeDefinitions.ToArray(), built.MaterialIndices.ToArray());
                                }
                            }

                            lodRenderers.Add(renderer);
                        }

                        if (lodRenderers.Count > 1)
                        {
                            LODGroup lodGroup = variant.GetComponent<LODGroup>();
                            if (lodGroup == null) lodGroup = variant.AddComponent<LODGroup>();
                            LOD[] lods = new LOD[lodRenderers.Count];
                            for (int lodIndex = 0; lodIndex < lods.Length; lodIndex++)
                            {
                                // The last LOD stays however small the model gets: Source models do not vanish in the distance.
                                float height = lodIndex == lods.Length - 1
                                    ? 0f
                                    : Mathf.Clamp01(0.60f / Mathf.Pow(2f, lodIndex));
                                lods[lodIndex] = new LOD(height, new Renderer[] { lodRenderers[lodIndex] });
                            }
                            lodGroup.SetLODs(lods);
                            lodGroup.RecalculateBounds();
                        }
                    }

                    bool groupHasMesh = false;
                    for (int i = 0; i < variants.Count && !groupHasMesh; i++)
                        groupHasMesh = variants[i].GetComponentInChildren<Renderer>(true) != null;
                    if (!groupHasMesh)
                    {
                        UnityEngine.Object.DestroyImmediate(groupObject);
                        continue;
                    }

                    if (!importBodygroupVariants && variants.Count > 1)
                    {
                        for (int i = 1; i < variants.Count; i++)
                            UnityEngine.Object.DestroyImmediate(variants[i]);
                        variants.RemoveRange(1, variants.Count - 1);
                    }

                    for (int i = 0; i < variants.Count; i++)
                        variants[i].SetActive(i == 0);

                    bodygroups.Add(new SourceBodygroupController.Group(groupObject.name, variants.ToArray()));
                }

                if (createdMeshCount == 0)
                    throw new InvalidDataException("No drawable meshes were found in the MDL/VVD/VTX files.");

                if (bodygroups.Count > 0)
                {
                    // Bodygroup data is optional. Some Source models can contain
                    // unusual/partial bodygroup records, so do not let the
                    // controller configuration abort the entire mesh import.
                    try
                    {
                        SourceBodygroupController controller = root.AddComponent<SourceBodygroupController>();
                        if (controller != null)
                        {
                            SourceBodygroupController.Group[] groups = bodygroups.ToArray();
                            bool validGroups = groups.Length > 0;
                            for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
                            {
                                if (groups[groupIndex] == null)
                                {
                                    validGroups = false;
                                    break;
                                }
                            }

                            if (validGroups)
                            {
                                controller.Configure(groups);
                                context.AddObjectToAsset("bodygroups", controller);
                            }
                            else
                            {
                                UnityEngine.Object.DestroyImmediate(controller);
                                context.LogImportWarning("Some bodygroup records were invalid, so bodygroup controls were skipped. The meshes were still imported.");
                            }
                        }
                    }
                    catch (Exception bodygroupException)
                    {
                        context.LogImportWarning("Bodygroup controls could not be created; continuing with the imported meshes. Details: " + bodygroupException);
                    }
                }

                if (importSourceEyes && importLegacyEyeControls && model.EyeDefinitions.Count > 0)
                {
                    // Eye data is optional. Human Source models commonly contain eyeball
                    // records, but the auxiliary eye-control components are not required
                    // to render the eye meshes. Keep those components isolated so a bad or
                    // incompatible eye-controller script cannot invalidate the whole MDL.
                    SourceEyeDefinition[] eyeDefinitions = SanitizeEyeDefinitions(model.EyeDefinitions, bones.Length, materials.Length);
                    if (eyeDefinitions.Length > 0)
                    {
                        bool eyeControllerCreated = false;
                        try
                        {
                            SourceEyeController eyeController = root.AddComponent<SourceEyeController>();
                            if (eyeController == null)
                                throw new InvalidOperationException("Unity could not create SourceEyeController.");

                            eyeController.Configure(eyeDefinitions, eyesLookAtCamera);
                            context.AddObjectToAsset("eyes", eyeController);
                            eyeControllerCreated = true;
                        }
                        catch (Exception eyeControllerException)
                        {
                            context.LogImportWarning("Source eye controller was skipped for this model. The eye geometry was still imported. Details: " + eyeControllerException);
                        }

                        try
                        {
                            SourceEyeRigEntry[] rigEntries = CreateEyeRig(root.transform, bones, new List<SourceEyeDefinition>(eyeDefinitions), scale);
                            SourceEyeRig eyeRig = root.AddComponent<SourceEyeRig>();
                            if (eyeRig == null)
                                throw new InvalidOperationException("Unity could not create SourceEyeRig.");

                            eyeRig.Configure(rigEntries, false);
                            context.AddObjectToAsset("eye_rig", eyeRig);

                            SourceEyeSfmRig sfmRig = CreateEyeSfmRig(root.transform, bones, new List<SourceEyeDefinition>(eyeDefinitions), scale, eyeRig);
                            if (sfmRig != null)
                            {
                                eyeRig.SetSfmRig(sfmRig);
                                context.AddObjectToAsset("eye_sfm_rig", sfmRig);
                            }

                            SourceEyeMaterialRigEntry[] materialEntries = CreateEyeMaterialRig(root.transform, bones, new List<SourceEyeDefinition>(eyeDefinitions), scale);
                            SourceEyeMaterialRig materialRig = root.AddComponent<SourceEyeMaterialRig>();
                            if (materialRig == null)
                                throw new InvalidOperationException("Unity could not create SourceEyeMaterialRig.");

                            materialRig.Configure(materialEntries);
                            context.AddObjectToAsset("eye_material_rig", materialRig);
                        }
                        catch (Exception eyeRigException)
                        {
                            context.LogImportWarning("Advanced eye controls were skipped for this model. The eye geometry was still imported." +
                                (eyeControllerCreated ? " SourceEyeController was created successfully." : "") +
                                " Details: " + eyeRigException);
                        }
                    }
                }

                if (importFlexes && model.FlexControllers.Count > 0 && model.FlexRules.Count > 0 &&
                    model.FlexDescriptors.Count > 0 && flexRenderers.Count > 0)
                {
                    SourceFlexControls controls = root.AddComponent<SourceFlexControls>();
                    string[] descriptorNames = new string[model.FlexDescriptors.Count];
                    for (int i = 0; i < descriptorNames.Length; i++)
                        descriptorNames[i] = model.FlexDescriptors[i];
                    controls.Configure(flexRenderers.ToArray(), descriptorNames, model.FlexControllers.ToArray(),
                        model.FlexUiControls.ToArray(), model.FlexRules.ToArray(), model.FlexOperations.ToArray());
                }

                if (importAnimations)
                    AddSequenceClips(context, root.transform, bones, model, scale);
                if (poseFromFirstSequence)
                    ApplyDefaultSequencePose(context, bones, model, scale);

                if (createHumanoid && bones.Length > 0)
                {
                    string humanoidError;
                    Avatar avatar = SourceHumanoidBuilder.Build(root, humanoidTPose, true, out humanoidError);
                    if (avatar != null)
                    {
                        context.AddObjectToAsset("humanoid_avatar", avatar);
                        SourceHumanoidBuilder.AssignAvatar(root, avatar);
                    }
                    else
                        context.LogImportWarning("Humanoid rig was not created: " + humanoidError);
                }

                context.AddObjectToAsset("main", root);
                context.SetMainObject(root);
            }
            catch (Exception exception)
            {
                context.LogImportError("Valve Source model import failed: " + exception.ToString());
            }
        }

        private static string FindVtxFile(string directory, string stem)
        {
            string[] suffixes = { ".dx90.vtx", ".dx80.vtx", ".dx11.vtx", ".sw.vtx", ".360.vtx", ".vtx" };
            for (int i = 0; i < suffixes.Length; i++)
            {
                string path = Path.Combine(directory, stem + suffixes[i]).Replace('\\', '/');
                if (File.Exists(path))
                    return path;
            }
            return Path.Combine(directory, stem + ".vtx").Replace('\\', '/');
        }

        private static SourceEyeRigEntry[] CreateEyeRig(Transform root, Transform[] bones,
            List<SourceEyeDefinition> definitions, float scale)
        {
            GameObject folder = new GameObject("Eye Controls");
            Transform controlsParent = FindEyeControlsParent(root, bones, definitions);
            folder.transform.SetParent(controlsParent != null ? controlsParent : root, false);

            SourceEyeRigEntry[] entries = new SourceEyeRigEntry[definitions.Count];
            for (int i = 0; i < definitions.Count; i++)
            {
                SourceEyeDefinition definition = definitions[i];
                Transform eyeBone = definition.BoneIndex >= 0 && definition.BoneIndex < bones.Length
                    ? bones[definition.BoneIndex]
                    : null;

                Transform followParent = eyeBone != null && eyeBone.parent != null ? eyeBone.parent : root;
                Transform targetParent = folder.transform;

                GameObject targetObject = new GameObject(
                    string.IsNullOrEmpty(definition.Name) ? "Eye_Target_" + i : definition.Name + "_Target");
                targetObject.transform.SetParent(targetParent, false);

                Vector3 sourceOriginUnity = ConvertVector(definition.Org) * scale;
                Vector3 worldOrigin = root.TransformPoint(sourceOriginUnity);

                Vector3 forwardUnity = ConvertVector(definition.Forward);
                Vector3 upUnity = ConvertVector(definition.Up);
                forwardUnity = SafeNormalize(forwardUnity, Vector3.forward);
                upUnity = SafeNormalize(Vector3.ProjectOnPlane(upUnity, forwardUnity), Vector3.up);

                // The target must NOT sit exactly at the eye center: a zero-length
                // look vector makes the eye stay at its rest rotation. Put it a
                // comfortable distance in front of the eyeball so moving the empty
                // immediately produces a stable aim vector.
                float targetDistance = Mathf.Max(0.12f, definition.Radius * scale * 8f);
                Vector3 targetWorld = worldOrigin + root.TransformDirection(forwardUnity) * targetDistance;
                targetObject.transform.position = targetWorld;

                Quaternion sourceWorldRotation = root.rotation * Quaternion.LookRotation(forwardUnity, upUnity);
                targetObject.transform.localRotation = Quaternion.Inverse(targetParent.rotation) * sourceWorldRotation;

                SourceEyeTarget target = targetObject.AddComponent<SourceEyeTarget>();
                target.Configure(i);

                Vector3 forwardWorld = root.TransformDirection(forwardUnity);
                Vector3 upWorld = root.TransformDirection(upUnity);
                Vector3 forwardBoneLocal = eyeBone != null
                    ? eyeBone.InverseTransformDirection(forwardWorld)
                    : followParent.InverseTransformDirection(forwardWorld);
                Vector3 upBoneLocal = eyeBone != null
                    ? eyeBone.InverseTransformDirection(upWorld)
                    : followParent.InverseTransformDirection(upWorld);
                Vector3 originParentLocal = followParent.InverseTransformPoint(worldOrigin);
                int sideSign = Mathf.Abs(originParentLocal.x) > 0.0001f ? (originParentLocal.x >= 0f ? 1 : -1) : 0;

                SourceEyeRigEntry entry = new SourceEyeRigEntry
                {
                    name = definition.Name,
                    boneIndex = definition.BoneIndex,
                    bone = eyeBone,
                    target = targetObject.transform,
                    followParent = followParent,
                    restForwardLocal = SafeNormalize(forwardBoneLocal, Vector3.forward),
                    restUpLocal = SafeNormalize(upBoneLocal, Vector3.up),
                    restCenterLocal = eyeBone != null
                        ? eyeBone.InverseTransformPoint(worldOrigin)
                        : followParent.InverseTransformPoint(worldOrigin),
                    restTargetLocalPosition = targetObject.transform.localPosition,
                    hasRestTargetLocalPosition = true,
                    sideSign = sideSign
                };
                entries[i] = entry;
            }
            return entries;
        }

        private static SourceEyeSfmRig CreateEyeSfmRig(Transform root, Transform[] bones,
            List<SourceEyeDefinition> definitions, float scale, SourceEyeRig eyeRig)
        {
            Transform controlsParent = FindEyeControlsParent(root, bones, definitions);
            if (controlsParent == null) controlsParent = root;

            GameObject folderObject = new GameObject("Eyes");
            folderObject.transform.SetParent(controlsParent, false);
            Transform folder = folderObject.transform;

            Vector3 centerWorld = controlsParent.position;
            Vector3 forwardWorld = controlsParent.forward;
            float averageRadius = 0.03f;
            if (definitions.Count > 0)
            {
                Vector3 sum = Vector3.zero;
                Vector3 fsum = Vector3.zero;
                float rsum = 0f;
                int valid = 0;
                for (int i = 0; i < definitions.Count; i++)
                {
                    SourceEyeDefinition d = definitions[i];
                    Vector3 orgWorld = root.TransformPoint(ConvertVector(d.Org) * scale);
                    Vector3 fw = root.TransformDirection(SafeNormalize(ConvertVector(d.Forward), Vector3.forward));
                    sum += orgWorld;
                    fsum += fw;
                    rsum += Mathf.Max(0.001f, d.Radius * scale);
                    valid++;
                }
                if (valid > 0)
                {
                    centerWorld = sum / valid;
                    forwardWorld = SafeNormalize(fsum, controlsParent.forward);
                    averageRadius = rsum / valid;
                }
            }

            float sliderTravel = Mathf.Max(0.06f, averageRadius * 8f);
            float targetDistance = Mathf.Max(0.75f, averageRadius * 35f);

            GameObject targetObject = new GameObject("viewTarget");
            targetObject.transform.SetParent(folder, false);
            targetObject.transform.position = centerWorld + forwardWorld * targetDistance;

            GameObject horizontalObject = new GameObject("eyes_rightleft");
            horizontalObject.transform.SetParent(folder, false);
            horizontalObject.transform.localPosition = Vector3.zero;
            SourceEyeSfmSlider horizontal = horizontalObject.AddComponent<SourceEyeSfmSlider>();
            horizontal.Configure(SourceEyeSfmControlAxis.Horizontal, horizontalObject.transform.localPosition,
                -45f, 45f, -sliderTravel, sliderTravel);

            GameObject verticalObject = new GameObject("eyes_updown");
            verticalObject.transform.SetParent(folder, false);
            verticalObject.transform.localPosition = Vector3.zero;
            SourceEyeSfmSlider vertical = verticalObject.AddComponent<SourceEyeSfmSlider>();
            vertical.Configure(SourceEyeSfmControlAxis.Vertical, verticalObject.transform.localPosition,
                -45f, 45f, -sliderTravel, sliderTravel);

            GameObject factorObject = new GameObject("localViewTargetFactor");
            factorObject.transform.SetParent(folder, false);
            factorObject.transform.localPosition = new Vector3(sliderTravel, 0f, 0f);
            SourceEyeSfmSlider factor = factorObject.AddComponent<SourceEyeSfmSlider>();
            factor.Configure(SourceEyeSfmControlAxis.Horizontal, factorObject.transform.localPosition,
                0f, 1f, -sliderTravel, sliderTravel);
            factor.SetValue(1f);

            GameObject convergenceObject = new GameObject("eyes_convergence");
            convergenceObject.transform.SetParent(folder, false);
            convergenceObject.transform.localPosition = Vector3.zero;
            SourceEyeSfmSlider convergence = convergenceObject.AddComponent<SourceEyeSfmSlider>();
            convergence.Configure(SourceEyeSfmControlAxis.Horizontal, convergenceObject.transform.localPosition,
                -15f, 15f, -sliderTravel * 0.5f, sliderTravel * 0.5f);

            SourceEyeSfmRig rig = root.GetComponent<SourceEyeSfmRig>();
            if (rig == null) rig = root.gameObject.AddComponent<SourceEyeSfmRig>();
            rig.Configure(eyeRig, targetObject.transform, horizontal, vertical, factor, convergence);
            rig.enabled = true;
            return rig;
        }

        private static SourceEyeMaterialRigEntry[] CreateEyeMaterialRig(Transform root, Transform[] bones,
            List<SourceEyeDefinition> definitions, float scale)
        {
            Transform controlsParent = FindEyeControlsParent(root, bones, definitions);
            if (controlsParent == null)
                controlsParent = root;

            GameObject folderObject = new GameObject("Eye Material Controls");
            folderObject.transform.SetParent(controlsParent, false);
            Transform folder = folderObject.transform;

            SourceEyeRenderer[] markers = root.GetComponentsInChildren<SourceEyeRenderer>(true);
            SourceEyeMaterialRigEntry[] entries = new SourceEyeMaterialRigEntry[definitions.Count];

            for (int eyeIndex = 0; eyeIndex < definitions.Count; eyeIndex++)
            {
                SourceEyeDefinition definition = definitions[eyeIndex];
                Transform eyeBone = definition.BoneIndex >= 0 && definition.BoneIndex < bones.Length
                    ? bones[definition.BoneIndex]
                    : null;

                GameObject controlObject = new GameObject(
                    string.IsNullOrEmpty(definition.Name) ? "Eye_" + eyeIndex + "_Material" : definition.Name + "_Material");
                Transform materialParent = eyeBone != null ? eyeBone : folder;
                controlObject.transform.SetParent(materialParent, false);
                controlObject.transform.localPosition = Vector3.zero;
                controlObject.transform.localRotation = Quaternion.identity;
                controlObject.transform.localScale = Vector3.one;

                SourceEyeMaterialControl control = controlObject.AddComponent<SourceEyeMaterialControl>();
                float radiusUnity = Mathf.Max(0.00001f, definition.Radius * scale);
                float positionToUv = Mathf.Clamp(1f / (radiusUnity * 2f), 4f, 80f);
                control.Configure(eyeIndex, controlObject.transform.localPosition,
                    controlObject.transform.localRotation, controlObject.transform.localScale, positionToUv);

                List<SourceEyeMaterialLink> links = new List<SourceEyeMaterialLink>();
                for (int markerIndex = 0; markerIndex < markers.Length; markerIndex++)
                {
                    SourceEyeRenderer rendererMarker = markers[markerIndex];
                    if (rendererMarker == null)
                        continue;

                    Renderer renderer = rendererMarker.GetComponent<Renderer>();
                    int[] sourceMaterialIndices = rendererMarker.SourceMaterialIndices;
                    if (renderer == null || sourceMaterialIndices == null)
                        continue;

                    Material[] rendererMaterials = renderer.sharedMaterials;
                    int slotCount = Math.Min(rendererMaterials.Length, sourceMaterialIndices.Length);
                    for (int slot = 0; slot < slotCount; slot++)
                    {
                        int sourceMaterialIndex = sourceMaterialIndices[slot];
                        if (sourceMaterialIndex != definition.MaterialIndex &&
                            sourceMaterialIndex != definition.IrisMaterialIndex)
                            continue;

                        Material material = rendererMaterials[slot];
                        if (material == null || material.shader == null ||
                            !string.Equals(material.shader.name, "Source/EyeRefract", StringComparison.OrdinalIgnoreCase))
                            continue;

                        links.Add(new SourceEyeMaterialLink
                        {
                            renderer = renderer,
                            materialSlot = slot
                        });
                    }
                }

                entries[eyeIndex] = new SourceEyeMaterialRigEntry
                {
                    name = definition.Name,
                    eyeIndex = eyeIndex,
                    control = control.transform,
                    links = links.ToArray()
                };
            }

            return entries;
        }

        private static Transform FindEyeControlsParent(Transform root, Transform[] bones, List<SourceEyeDefinition> definitions)
        {
            // Prefer a shared head/face/neck bone so every editable eye target follows the
            // character's head animation while remaining grouped in one visible hierarchy.
            string[] preferred = { "head", "face", "neck" };
            for (int p = 0; p < preferred.Length; p++)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null && bones[i].name.IndexOf(preferred[p], StringComparison.OrdinalIgnoreCase) >= 0)
                        return bones[i];
                }
            }

            for (int i = 0; i < definitions.Count; i++)
            {
                int index = definitions[i].BoneIndex;
                if (index >= 0 && index < bones.Length && bones[index] != null && bones[index].parent != null)
                    return bones[index].parent;
            }
            return root;
        }

        private static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
        {
            return value.sqrMagnitude > 0.000001f ? value.normalized : fallback;
        }

        private static SourceEyeDefinition[] SanitizeEyeDefinitions(List<SourceEyeDefinition> definitions, int boneCount, int materialCount)
        {
            if (definitions == null || definitions.Count == 0)
                return new SourceEyeDefinition[0];

            List<SourceEyeDefinition> valid = new List<SourceEyeDefinition>(definitions.Count);
            for (int i = 0; i < definitions.Count; i++)
            {
                SourceEyeDefinition source = definitions[i];
                if (source == null)
                    continue;

                SourceEyeDefinition eye = new SourceEyeDefinition
                {
                    EyeIndex = valid.Count,
                    Name = string.IsNullOrEmpty(source.Name) ? "Eye_" + valid.Count : source.Name,
                    BoneIndex = source.BoneIndex >= 0 && source.BoneIndex < boneCount ? source.BoneIndex : -1,
                    Org = source.Org,
                    Radius = IsFinite(source.Radius) && source.Radius > 0f ? source.Radius : 0.03f,
                    Up = source.Up,
                    Forward = source.Forward,
                    MaterialIndex = source.MaterialIndex >= 0 && source.MaterialIndex < materialCount ? source.MaterialIndex : -1,
                    IrisMaterialIndex = source.IrisMaterialIndex >= 0 && source.IrisMaterialIndex < materialCount ? source.IrisMaterialIndex : -1,
                    IrisScale = IsFinite(source.IrisScale) && source.IrisScale > 0f ? source.IrisScale : 1f,
                    IrisWidth = IsFinite(source.IrisWidth) && source.IrisWidth > 0f ? source.IrisWidth : 0f
                };

                valid.Add(eye);
            }

            return valid.ToArray();
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>
        /// Poses the skeleton in frame 0 of the model's first sequence (its first blend), the pose SFM and
        /// the model viewer show. Delta (additive) sequences are skipped: they are not a pose by themselves.
        /// </summary>
        private static void ApplyDefaultSequencePose(AssetImportContext context, Transform[] bones, SourceModel model, float scale)
        {
            if (bones.Length == 0 || model.Sequences.Count == 0) return;
            SourceSequence sequence = FindIdleSequence(model);
            if (sequence.AnimationIndices.Count == 0 || (sequence.Flags & 0x0004) != 0) return;
            int animationIndex = sequence.AnimationIndices[0];
            if (animationIndex < 0 || animationIndex >= model.Animations.Count) return;
            SourceAnimationDescriptor animation = model.Animations[animationIndex];
            if ((animation.Flags & 0x0004) != 0 || (animation.Flags & 0x20) != 0) return;
            try
            {
                Vector3[] positions = new Vector3[bones.Length];
                Quaternion[] rotations = new Quaternion[bones.Length];
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    SourceBone sourceBone = model.Bones[bone];
                    positions[bone] = sourceBone.Position;
                    Vector4 q = sourceBone.Quaternion;
                    rotations[bone] = new Quaternion(q.x, q.y, q.z, q.w);
                }
                DecodeAnimationFrame(model, animation, 0, sequence, positions, rotations);
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    if (bones[bone] == null) continue;
                    // Root bones keep their rest transform: Source sequences often bake the model's
                    // facing (e.g. a 90 degree turn) into the root, which would turn the whole model.
                    if (model.Bones[bone].ParentIndex < 0) continue;
                    Vector3 position = ConvertVector(positions[bone]) * scale;
                    Quaternion rotation = ConvertQuaternion(rotations[bone]);
                    if (!IsFinite(position.x) || !IsFinite(position.y) || !IsFinite(position.z) ||
                        !IsFinite(rotation.x) || !IsFinite(rotation.y) || !IsFinite(rotation.z) || !IsFinite(rotation.w))
                        continue;
                    bones[bone].localPosition = position;
                    bones[bone].localRotation = Quaternion.Normalize(rotation);
                }
            }
            catch (Exception exception)
            {
                context.LogImportWarning("The SFM default pose (first sequence '" + sequence.Name + "') could not be applied; the rest pose is used. " + exception.Message);
            }
        }

        /// <summary>The sequence named "idle" if there is one, then the first one with "idle" in its name, else the first sequence.</summary>
        private static SourceSequence FindIdleSequence(SourceModel model)
        {
            foreach (SourceSequence candidate in model.Sequences)
                if (string.Equals(candidate.Name, "idle", StringComparison.OrdinalIgnoreCase) && candidate.AnimationIndices.Count > 0 && (candidate.Flags & 0x0004) == 0)
                    return candidate;
            foreach (SourceSequence candidate in model.Sequences)
                if (candidate.Name != null && candidate.Name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 && candidate.AnimationIndices.Count > 0 && (candidate.Flags & 0x0004) == 0)
                    return candidate;
            return model.Sequences[0];
        }

        private static void AddSequenceClips(AssetImportContext context, Transform modelRoot,
            Transform[] bones, SourceModel model, float scale)
        {
            if (model.Sequences.Count == 0 || bones.Length == 0)
                return;

            int clipCount = 0;
            for (int sequenceIndex = 0; sequenceIndex < model.Sequences.Count; sequenceIndex++)
            {
                SourceSequence sequence = model.Sequences[sequenceIndex];
                if (sequence.AnimationIndices.Count == 0)
                    continue;
                if (sequence.HasAutoLayers)
                    context.LogImportWarning("Sequence '" + sequence.Name + "' uses Source autolayers. Its base animation is imported, but the layered animation blending is not represented in the Unity clip.");

                for (int blendIndex = 0; blendIndex < sequence.AnimationIndices.Count; blendIndex++)
                {
                    int animationIndex = sequence.AnimationIndices[blendIndex];
                    if (animationIndex < 0 || animationIndex >= model.Animations.Count)
                    {
                        context.LogImportWarning("Sequence '" + sequence.Name + "' refers to an invalid local animation and was skipped.");
                        continue;
                    }

                    SourceAnimationDescriptor animation = model.Animations[animationIndex];
                    try
                    {
                        AnimationClip clip = CreateAnimationClip(modelRoot, bones, model, sequence, animation, scale);
                        if (sequence.AnimationIndices.Count > 1)
                            clip.name = sequence.Name + "_blend" + (blendIndex + 1);
                        else
                            clip.name = sequence.Name;
                        context.AddObjectToAsset("sequence_" + sequenceIndex + "_" + blendIndex, clip);
                        clipCount++;
                    }
                    catch (Exception exception)
                    {
                        context.LogImportWarning("Could not import sequence '" + sequence.Name + "' (blend " + (blendIndex + 1) + "): " + exception.Message);
                    }
                }
            }

            if (clipCount == 0 && model.Sequences.Count > 0)
                context.LogImportWarning("No usable animation sequence clips were found. External sequence data may require the matching .ani file beside the .mdl.");
        }

        private static AnimationClip CreateAnimationClip(Transform modelRoot, Transform[] bones,
            SourceModel model, SourceSequence sequence, SourceAnimationDescriptor animation, float scale)
        {
            int frameCount = Mathf.Clamp(animation.FrameCount, 1, 20000);
            float fps = animation.Fps > 0.01f && !float.IsNaN(animation.Fps) && !float.IsInfinity(animation.Fps) ? animation.Fps : 30f;
            List<Keyframe>[] posX = NewKeyListArray(bones.Length);
            List<Keyframe>[] posY = NewKeyListArray(bones.Length);
            List<Keyframe>[] posZ = NewKeyListArray(bones.Length);
            List<Keyframe>[] rotX = NewKeyListArray(bones.Length);
            List<Keyframe>[] rotY = NewKeyListArray(bones.Length);
            List<Keyframe>[] rotZ = NewKeyListArray(bones.Length);
            List<Keyframe>[] rotW = NewKeyListArray(bones.Length);

            for (int frame = 0; frame < frameCount; frame++)
            {
                Vector3[] positions = new Vector3[bones.Length];
                Quaternion[] rotations = new Quaternion[bones.Length];
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    SourceBone sourceBone = model.Bones[bone];
                    positions[bone] = sourceBone.Position;
                    Vector4 q = sourceBone.Quaternion;
                    rotations[bone] = new Quaternion(q.x, q.y, q.z, q.w);
                }

                if ((animation.Flags & 0x20) == 0)
                    DecodeAnimationFrame(model, animation, frame, sequence, positions, rotations);

                float time = frame / fps;
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    Vector3 position = ConvertVector(positions[bone]) * scale;
                    Quaternion rotation = ConvertQuaternion(rotations[bone]);
                    posX[bone].Add(new Keyframe(time, position.x));
                    posY[bone].Add(new Keyframe(time, position.y));
                    posZ[bone].Add(new Keyframe(time, position.z));
                    rotX[bone].Add(new Keyframe(time, rotation.x));
                    rotY[bone].Add(new Keyframe(time, rotation.y));
                    rotZ[bone].Add(new Keyframe(time, rotation.z));
                    rotW[bone].Add(new Keyframe(time, rotation.w));
                }
            }

            if (frameCount == 1)
            {
                float endTime = 1f / fps;
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    DuplicateLastKey(posX[bone], endTime); DuplicateLastKey(posY[bone], endTime); DuplicateLastKey(posZ[bone], endTime);
                    DuplicateLastKey(rotX[bone], endTime); DuplicateLastKey(rotY[bone], endTime); DuplicateLastKey(rotZ[bone], endTime); DuplicateLastKey(rotW[bone], endTime);
                }
            }

            AnimationClip clip = new AnimationClip
            {
                frameRate = fps,
                legacy = false,
                wrapMode = (sequence.Flags & 0x0001) != 0 ? WrapMode.Loop : WrapMode.ClampForever
            };
            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = (sequence.Flags & 0x0001) != 0;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            for (int bone = 0; bone < bones.Length; bone++)
            {
                string path = AnimationUtility.CalculateTransformPath(bones[bone], modelRoot);
                SetTransformCurve(clip, path, "m_LocalPosition.x", posX[bone]);
                SetTransformCurve(clip, path, "m_LocalPosition.y", posY[bone]);
                SetTransformCurve(clip, path, "m_LocalPosition.z", posZ[bone]);
                SetTransformCurve(clip, path, "m_LocalRotation.x", rotX[bone]);
                SetTransformCurve(clip, path, "m_LocalRotation.y", rotY[bone]);
                SetTransformCurve(clip, path, "m_LocalRotation.z", rotZ[bone]);
                SetTransformCurve(clip, path, "m_LocalRotation.w", rotW[bone]);
            }
            clip.EnsureQuaternionContinuity();
            return clip;
        }

        private static List<Keyframe>[] NewKeyListArray(int count)
        {
            List<Keyframe>[] result = new List<Keyframe>[count];
            for (int i = 0; i < count; i++) result[i] = new List<Keyframe>();
            return result;
        }

        private static void DuplicateLastKey(List<Keyframe> keys, float time)
        {
            Keyframe last = keys[keys.Count - 1];
            last.time = time;
            keys.Add(last);
        }

        private static void SetTransformCurve(AnimationClip clip, string path, string property, List<Keyframe> keys)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property),
                new AnimationCurve(keys.ToArray()));
        }

        private static void DecodeAnimationFrame(SourceModel model, SourceAnimationDescriptor animation,
            int frame, SourceSequence sequence, Vector3[] positions, Quaternion[] rotations)
        {
            int block = animation.AnimationBlock;
            int index = animation.AnimationIndex;
            int localFrame = frame;
            if (animation.SectionFrames > 0 && animation.Sections.Count > 0)
            {
                int section;
                if (animation.FrameCount > animation.SectionFrames && frame == animation.FrameCount - 1)
                {
                    section = animation.FrameCount / animation.SectionFrames + 1;
                    localFrame = 0;
                }
                else
                {
                    section = frame / animation.SectionFrames;
                    localFrame = frame - section * animation.SectionFrames;
                }
                if (section < 0 || section >= animation.Sections.Count)
                    throw new InvalidDataException("The animation section table is incomplete.");
                block = animation.Sections[section].AnimationBlock;
                index = animation.Sections[section].AnimationIndex;
            }

            LittleEndianData source;
            int start;
            int end;
            if (block == 0)
            {
                source = model.MdlData;
                start = checked(animation.EntryOffset + index);
                end = source.Length;
            }
            else if (block > 0)
            {
                if (model.AnimationData == null)
                    throw new InvalidDataException("This sequence uses external animation blocks. Place the matching .ani file beside the .mdl.");
                if (block >= model.AnimationBlocks.Count)
                    throw new InvalidDataException("The sequence refers to an invalid animation block.");
                SourceAnimationBlock animationBlock = model.AnimationBlocks[block];
                source = model.AnimationData;
                start = checked(animationBlock.DataStart + index);
                end = animationBlock.DataEnd > animationBlock.DataStart ? animationBlock.DataEnd : source.Length;
            }
            else
            {
                throw new InvalidDataException("The sequence animation data is marked unavailable in the MDL.");
            }

            if (start < 0 || start >= end || end > source.Length)
                throw new InvalidDataException("The sequence animation block points outside its file.");
            bool sequenceDelta = (sequence.Flags & 0x0004) != 0;
            bool[] seenBones = new bool[positions.Length];
            int record = start;
            for (int guard = 0; guard < positions.Length * 2 + 32; guard++)
            {
                if (record < start || record + 4 > end)
                    throw new InvalidDataException("A compressed animation bone record points outside its block.");
                int bone = source.ReadByte(record);
                short nextOffset = source.ReadInt16(record + 2);
                bool hasWeight = bone >= 0 && bone < sequence.BoneWeights.Count && sequence.BoneWeights[bone] > 0f;
                if (bone < positions.Length && hasWeight && !seenBones[bone])
                {
                    seenBones[bone] = true;
                    DecodeBoneAnimation(source, record, end, localFrame, animation.Flags, sequenceDelta,
                        model.Bones[bone], ref positions[bone], ref rotations[bone]);
                }
                if (nextOffset == 0)
                    break;
                if (nextOffset < 4 || record + nextOffset <= record || record + nextOffset >= end)
                    throw new InvalidDataException("A compressed animation has an invalid next-bone offset.");
                record += nextOffset;
            }
        }

        private static void DecodeBoneAnimation(LittleEndianData data, int record, int end, int frame,
            int animationFlags, bool sequenceDelta, SourceBone bone, ref Vector3 position, ref Quaternion rotation)
        {
            int flags = data.ReadByte(record + 1);
            int payload = record + 4;
            bool delta = sequenceDelta || (animationFlags & 0x0004) != 0 || (flags & 0x10) != 0;
            Vector3 animatedPosition = delta ? Vector3.zero : bone.Position;
            Quaternion animatedRotation = delta ? Quaternion.identity :
                new Quaternion(bone.Quaternion.x, bone.Quaternion.y, bone.Quaternion.z, bone.Quaternion.w);

            if ((flags & 0x02) != 0)
            {
                animatedRotation = ReadQuaternion48(data, payload);
                payload += 6;
            }
            else if ((flags & 0x20) != 0)
            {
                animatedRotation = ReadQuaternion64(data, payload);
                payload += 8;
            }
            else if ((flags & 0x08) != 0)
            {
                Vector3 angle = new Vector3(
                    ReadAnimatedComponent(data, payload, 0, frame, bone.RotationScale.x, end),
                    ReadAnimatedComponent(data, payload, 1, frame, bone.RotationScale.y, end),
                    ReadAnimatedComponent(data, payload, 2, frame, bone.RotationScale.z, end));
                if (!delta) angle += bone.Rotation;
                animatedRotation = SourceAngleQuaternion(angle);
            }
            if ((flags & 0x01) != 0)
            {
                animatedPosition = new Vector3(data.ReadHalf(payload), data.ReadHalf(payload + 2), data.ReadHalf(payload + 4));
            }
            else if ((flags & 0x04) != 0)
            {
                int positionPointer = payload + (((flags & 0x08) != 0) ? 6 : 0);
                animatedPosition = new Vector3(
                    ReadAnimatedComponent(data, positionPointer, 0, frame, bone.PositionScale.x, end),
                    ReadAnimatedComponent(data, positionPointer, 1, frame, bone.PositionScale.y, end),
                    ReadAnimatedComponent(data, positionPointer, 2, frame, bone.PositionScale.z, end));
                if (!delta) animatedPosition += bone.Position;
            }

            if (delta)
            {
                position = bone.Position + animatedPosition;
                rotation = new Quaternion(bone.Quaternion.x, bone.Quaternion.y, bone.Quaternion.z, bone.Quaternion.w) * animatedRotation;
            }
            else
            {
                position = animatedPosition;
                rotation = animatedRotation;
            }
        }

        private static float ReadAnimatedComponent(LittleEndianData data, int pointer, int component, int frame, float scale, int end)
        {
            if (pointer < 0 || pointer + 6 > end)
                throw new InvalidDataException("An animation value pointer lies outside its block.");
            short relative = data.ReadInt16(pointer + component * 2);
            if (relative <= 0)
                return 0f;
            int value = checked(pointer + relative);
            int remainingFrame = frame;
            for (int guard = 0; guard < 4096; guard++)
            {
                if (value < 0 || value + 2 > end)
                    throw new InvalidDataException("A compressed animation value stream is truncated.");
                int valid = data.ReadByte(value);
                int total = data.ReadByte(value + 1);
                if (total <= 0 || valid > total)
                    throw new InvalidDataException("A compressed animation value run is invalid.");
                if (total <= remainingFrame)
                {
                    remainingFrame -= total;
                    value = checked(value + (valid + 1) * 2);
                    continue;
                }
                if (valid == 0)
                    return 0f;
                int sample = Math.Min(remainingFrame, valid - 1);
                int sampleOffset = checked(value + (sample + 1) * 2);
                if (sampleOffset + 2 > end)
                    throw new InvalidDataException("A compressed animation sample is truncated.");
                return data.ReadInt16(sampleOffset) * scale;
            }
            throw new InvalidDataException("A compressed animation value stream did not terminate.");
        }

        private static Quaternion ReadQuaternion48(LittleEndianData data, int offset)
        {
            float x = (data.ReadUInt16(offset) - 32768f) / 32768f;
            float y = (data.ReadUInt16(offset + 2) - 32768f) / 32768f;
            ushort packedZ = data.ReadUInt16(offset + 4);
            float z = ((packedZ & 0x7fff) - 16384f) / 16384f;
            float w = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y - z * z));
            if ((packedZ & 0x8000) != 0) w = -w;
            Quaternion q = new Quaternion(x, y, z, w);
            return QuaternionMagnitudeSquared(q) > 0.000001f ? q.normalized : Quaternion.identity;
        }

        private static Quaternion ReadQuaternion64(LittleEndianData data, int offset)
        {
            ulong packed = data.ReadUInt64(offset);
            const ulong mask = (1UL << 21) - 1UL;
            float x = ((long)(packed & mask) - 1048576L) / 1048576.5f;
            float y = ((long)((packed >> 21) & mask) - 1048576L) / 1048576.5f;
            float z = ((long)((packed >> 42) & mask) - 1048576L) / 1048576.5f;
            float w = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y - z * z));
            if ((packed & (1UL << 63)) != 0) w = -w;
            Quaternion q = new Quaternion(x, y, z, w);
            return QuaternionMagnitudeSquared(q) > 0.000001f ? q.normalized : Quaternion.identity;
        }

        private static Quaternion SourceAngleQuaternion(Vector3 radians)
        {
            float sx = Mathf.Sin(radians.x * 0.5f), cx = Mathf.Cos(radians.x * 0.5f);
            float sy = Mathf.Sin(radians.y * 0.5f), cy = Mathf.Cos(radians.y * 0.5f);
            float sz = Mathf.Sin(radians.z * 0.5f), cz = Mathf.Cos(radians.z * 0.5f);
            Quaternion source = new Quaternion(
                sx * cy * cz - cx * sy * sz,
                cx * sy * cz + sx * cy * sz,
                cx * cy * sz - sx * sy * cz,
                cx * cy * cz + sx * sy * sz);
            return QuaternionMagnitudeSquared(source) > 0.000001f ? source.normalized : Quaternion.identity;
        }

        private static float QuaternionMagnitudeSquared(Quaternion value)
        {
            return value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w;
        }

        private static Material[] CreateMaterials(AssetImportContext context, List<string> names, List<string> textureDirectories)
        {
            int named = names.Count;   // the made-up name below is not a missing material
            if (names.Count == 0)
                names.Add("SourceMaterial");

            // Use the Source shader when it exists, but never abort geometry import just
            // because a shader asset was not installed or failed to compile. The fallback
            // may not reproduce Source VMT effects, but it lets the model and mesh import.
            Shader shader = Shader.Find("Source/SourceGeneric");
            if (shader == null)
            {
                string[] fallbackShaders =
                {
                    "Standard",
                    "Universal Render Pipeline/Lit",
                    "Unlit/Color",
                    "Legacy Shaders/Diffuse"
                };
                for (int fallbackIndex = 0; fallbackIndex < fallbackShaders.Length && shader == null; fallbackIndex++)
                    shader = Shader.Find(fallbackShaders[fallbackIndex]);

                if (shader == null)
                    throw new InvalidOperationException("Unity could not find Source/SourceGeneric or a built-in fallback shader. The model cannot create materials until a shader is available.");

                context.LogImportWarning("Shader 'Source/SourceGeneric' was not found. The MDL will import using fallback shader '" + shader.name + "'; Source VMT effects may not be reproduced.");
            }

            Material[] result = new Material[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                string displayName = string.IsNullOrWhiteSpace(names[i]) ? "SourceMaterial_" + i : names[i];
                string vmtPath = FindVmtPath(context.assetPath, displayName, textureDirectories);
                if (!string.IsNullOrEmpty(vmtPath))
                {
                    string editableMaterialPath = Path.ChangeExtension(vmtPath, ".mat").Replace('\\', '/');
                    context.DependsOnSourceAsset(vmtPath);
                    Material editableMaterial = AssetDatabase.LoadAssetAtPath<Material>(editableMaterialPath);
                    if (editableMaterial != null)
                    {
                        context.DependsOnSourceAsset(editableMaterialPath);
                        result[i] = editableMaterial;
                        continue;
                    }

                    Material importedVmtMaterial = AssetDatabase.LoadAssetAtPath<Material>(vmtPath);
                    if (importedVmtMaterial != null)
                    {
                        // The postprocessor creates a standalone .mat and reimports this model
                        // if the VMT and model were imported in the same asset pass.
                        result[i] = importedVmtMaterial;
                        continue;
                    }
                }

                string modelMaterialPath = FindExistingEditableModelMaterialPath(context.assetPath, displayName);
                Material modelMaterial = string.IsNullOrEmpty(modelMaterialPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<Material>(modelMaterialPath);
                if (modelMaterial != null)
                {
                    context.DependsOnSourceAsset(modelMaterialPath);
                    result[i] = modelMaterial;
                    continue;
                }

                // A temporary subasset is used for this first import only. The postprocessor
                // copies it to a normal .mat file, then reimports the model to use that asset.
                Material material = new Material(shader) { name = displayName };
                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", Color.white);
                else if (material.HasProperty("_Color"))
                    material.SetColor("_Color", Color.white);
                if (i < named) SourceMissing.Mark(material);
                context.AddObjectToAsset("material_" + i, material);
                result[i] = material;
            }
            return result;
        }

        private static string FindExistingEditableModelMaterialPath(string mdlAssetPath, string materialName)
        {
            string primaryPath = GetEditableModelMaterialPath(mdlAssetPath, materialName);
            if (string.IsNullOrEmpty(primaryPath))
                return null;

            if (AssetDatabase.LoadAssetAtPath<Material>(primaryPath) != null)
                return primaryPath;

            string mdlDirectory = Path.GetDirectoryName(mdlAssetPath).Replace('\\', '/');
            string materialRelativePath = NormalizeMaterialName(materialName);
            if (string.IsNullOrEmpty(materialRelativePath))
                return primaryPath;

            string adjacentPath = mdlDirectory + "/" + materialRelativePath + ".mat";
            return AssetDatabase.LoadAssetAtPath<Material>(adjacentPath) != null ? adjacentPath : primaryPath;
        }

        internal static string GetEditableModelMaterialPath(string mdlAssetPath, string materialName)
        {
            string materialRelativePath = NormalizeMaterialName(materialName);
            if (string.IsNullOrEmpty(materialRelativePath))
                return null;

            string mdlDirectory = Path.GetDirectoryName(mdlAssetPath).Replace('\\', '/');
            return mdlDirectory + "/materials/" + materialRelativePath + ".mat";
        }

        private static string NormalizeMaterialName(string materialName)
        {
            if (string.IsNullOrWhiteSpace(materialName))
                return null;

            string relative = materialName.Trim().Trim('"').Replace('\\', '/').TrimStart('/');
            if (relative.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - 4);
            if (relative.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - 4);

            string[] parts = relative.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(parts[i]) || parts[i] == "." || parts[i] == ".." ||
                    parts[i].IndexOf(':') >= 0)
                    return null;
                char[] invalidCharacters = Path.GetInvalidFileNameChars();
                for (int characterIndex = 0; characterIndex < invalidCharacters.Length; characterIndex++)
                    parts[i] = parts[i].Replace(invalidCharacters[characterIndex], '_');
            }
            return string.Join("/", parts);
        }

        internal static string FindVmtPath(string mdlAssetPath, string materialName, List<string> textureDirectories)
        {
            string relative = materialName.Trim().Trim('"').Replace('\\', '/');
            if (relative.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - 4);
            string mdlDirectory = Path.GetDirectoryName(mdlAssetPath).Replace('\\', '/');
            // The copied materials mirror Source's folders, so look them up in Source's order first: each
            // $cdmaterials folder of the model in turn ("" = materials root). A bare name must not win over
            // the model's own folder (e.g. models/x/metal.vmt over a root metal.vmt).
            List<string> candidates = new List<string>();
            for (int i = 0; i < textureDirectories.Count; i++)
            {
                string directory = (textureDirectories[i] ?? string.Empty).Trim().Trim('"').Replace('\\', '/').Trim('/');
                candidates.Add(mdlDirectory + "/materials/" + (directory.Length == 0 ? string.Empty : directory + "/") + relative + ".vmt");
            }
            candidates.Add(mdlDirectory + "/" + relative + ".vmt");
            candidates.Add(mdlDirectory + "/materials/" + relative + ".vmt");
            candidates.Add("Assets/materials/" + relative + ".vmt");
            candidates.Add("Assets/Materials/" + relative + ".vmt");
            for (int i = 0; i < textureDirectories.Count; i++)
            {
                string directory = textureDirectories[i].Trim().Trim('"').Replace('\\', '/').TrimStart('/');
                if (directory.Length == 0) continue;
                candidates.Add(mdlDirectory + "/materials/" + directory + "/" + relative + ".vmt");
                candidates.Add(mdlDirectory + "/materials/" + directory + "/" + Path.GetFileName(relative) + ".vmt");
                candidates.Add("Assets/materials/" + directory + "/" + relative + ".vmt");
                candidates.Add("Assets/materials/" + directory + "/" + Path.GetFileName(relative) + ".vmt");
                candidates.Add("Assets/Materials/" + directory + "/" + relative + ".vmt");
                candidates.Add("Assets/Materials/" + directory + "/" + Path.GetFileName(relative) + ".vmt");
            }
            string ancestor = mdlDirectory;
            while (ancestor.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                // A session import keeps materials beside models/: <content>/materials/<$cdmaterials>/name.vmt.
                for (int i = 0; i < textureDirectories.Count; i++)
                {
                    string directory = (textureDirectories[i] ?? string.Empty).Trim().Trim('"').Replace('\\', '/').Trim('/');
                    if (directory.Length == 0) continue;
                    candidates.Add(ancestor + "/materials/" + directory + "/" + relative + ".vmt");
                    candidates.Add(ancestor + "/materials/" + directory + "/" + Path.GetFileName(relative) + ".vmt");
                }
                candidates.Add(ancestor + "/materials/" + relative + ".vmt");
                ancestor = Path.GetDirectoryName(ancestor).Replace('\\', '/');
                if (string.IsNullOrEmpty(ancestor) || ancestor == "Assets") break;
            }
            string normalizedPath = mdlAssetPath.Replace('\\', '/');
            int materialsIndex = normalizedPath.IndexOf("/materials/", StringComparison.OrdinalIgnoreCase);
            if (materialsIndex >= 0)
                candidates.Add(normalizedPath.Substring(0, materialsIndex + 11) + relative + ".vmt");

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            for (int i = 0; i < candidates.Count; i++)
            {
                string candidate = candidates[i].Replace('\\', '/');
                string absolute = Path.Combine(projectRoot, candidate.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(absolute)) return SourceMaterialImportUtility.OnDiskAssetPath(candidate) ?? candidate;
            }
            return null;
        }

        private static Material[] ResolveMaterials(List<int> materialIndices, Material[] materials)
        {
            Material[] result = new Material[materialIndices.Count];
            for (int i = 0; i < result.Length; i++)
            {
                int materialIndex = materialIndices[i];
                result[i] = materialIndex >= 0 && materialIndex < materials.Length
                    ? materials[materialIndex]
                    : materials[0];
            }
            return result;
        }

        private static Transform[] CreateSkeleton(Transform modelRoot, List<SourceBone> sourceBones, float scale)
        {
            if (sourceBones.Count == 0)
                return Array.Empty<Transform>();

            GameObject skeleton = new GameObject("Skeleton");
            skeleton.transform.SetParent(modelRoot, false);
            Transform[] result = new Transform[sourceBones.Count];
            for (int i = 0; i < sourceBones.Count; i++)
            {
                string boneName = string.IsNullOrWhiteSpace(sourceBones[i].Name) ? "Bone_" + i : sourceBones[i].Name;
                GameObject boneObject = new GameObject(boneName);
                result[i] = boneObject.transform;
            }

            for (int i = 0; i < sourceBones.Count; i++)
            {
                int parent = sourceBones[i].ParentIndex;
                Transform parentTransform = parent >= 0 && parent < result.Length ? result[parent] : skeleton.transform;
                result[i].SetParent(parentTransform, false);
            }

            for (int i = 0; i < sourceBones.Count; i++)
            {
                SourceBone bone = sourceBones[i];
                result[i].localPosition = ConvertVector(bone.Position) * scale;
                Quaternion sourceRotation = new Quaternion(bone.Quaternion.x, bone.Quaternion.y, bone.Quaternion.z, bone.Quaternion.w);
                result[i].localRotation = ConvertQuaternion(sourceRotation);
            }
            return result;
        }

        private static Transform FindRootBone(Transform[] bones, List<SourceBone> sourceBones)
        {
            for (int i = 0; i < bones.Length; i++)
                if (sourceBones[i].ParentIndex < 0)
                    return bones[i];
            return bones.Length > 0 ? bones[0] : null;
        }

        private static Matrix4x4[] CreateBindPoses(Transform[] bones, List<SourceBone> sourceBones, Transform meshTransform, float scale)
        {
            // Source -> Unity basis: unity = (-y, z, x). Orthonormal, so its inverse is its transpose.
            Matrix4x4 basis = Matrix4x4.zero;
            basis[0, 1] = -1f;
            basis[1, 2] = 1f;
            basis[2, 0] = 1f;
            basis[3, 3] = 1f;
            Matrix4x4 basisInverse = basis.transpose;

            // Bones and vertices share the model space of the "Skeleton" object (bone parent of all roots).
            Transform skeleton = null;
            for (int i = 0; i < bones.Length && skeleton == null; i++)
                if (sourceBones != null && i < sourceBones.Count && sourceBones[i].ParentIndex < 0)
                    skeleton = bones[i].parent;
            Matrix4x4 meshToModel = skeleton != null
                ? skeleton.worldToLocalMatrix * meshTransform.localToWorldMatrix
                : Matrix4x4.identity;

            Matrix4x4[] result = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (skeleton != null && sourceBones != null && i < sourceBones.Count && sourceBones[i].HasPoseToBone)
                {
                    // Use the MDL's own inverse bind matrix so the mesh is skinned exactly like Source
                    // does it (bone pose * poseToBone). Rebuilding it from the default pose distorts
                    // any vertex whose bone's default pose differs from its bind pose.
                    Matrix4x4 source = sourceBones[i].PoseToBone;
                    source.m03 *= scale;
                    source.m13 *= scale;
                    source.m23 *= scale;
                    result[i] = basis * source * basisInverse * meshToModel;
                }
                else
                {
                    result[i] = bones[i].worldToLocalMatrix * meshTransform.localToWorldMatrix;
                }
            }
            return result;
        }

        private static BuiltMesh BuildMesh(SourceMdlModel mdlModel, List<SourceVtxMesh> vtxMeshes, SourceVertex[] vertices, List<string> flexDescriptors, int boneCount, float scale, List<SourceEyeDefinition> eyeballs)
        {
            if (mdlModel.Meshes.Count != vtxMeshes.Count)
                throw new InvalidDataException("The MDL and VTX mesh counts do not match for model " + mdlModel.Name + ".");
            int meshCount = mdlModel.Meshes.Count;
            if (meshCount == 0)
                return new BuiltMesh();

            List<Vector3> positions = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Vector4> eyeData0 = new List<Vector4>();
            List<Vector4> eyeData1 = new List<Vector4>();
            List<Vector4> eyeData2 = new List<Vector4>();
            List<Vector4> eyeData3 = new List<Vector4>(); // x = Source eye index, w = valid
            List<BoneWeight> weights = new List<BoneWeight>();
            List<int> sourceMeshIndices = new List<int>();
            List<int> sourceVertexIndices = new List<int>();
            List<int[]> submeshTriangles = new List<int[]>(meshCount);
            List<int> materialIndices = new List<int>(meshCount);
            int triangleCount = 0;

            for (int meshIndex = 0; meshIndex < meshCount; meshIndex++)
            {
                SourceMdlMesh mdlMesh = mdlModel.Meshes[meshIndex];
                SourceVtxMesh vtxMesh = vtxMeshes[meshIndex];
                List<int> triangles = new List<int>();
                materialIndices.Add(mdlMesh.MaterialIndex);

                for (int groupIndex = 0; groupIndex < vtxMesh.StripGroups.Count; groupIndex++)
                {
                    SourceStripGroup group = vtxMesh.StripGroups[groupIndex];
                    int groupBase = positions.Count;
                    for (int vertexIndex = 0; vertexIndex < group.Vertices.Count; vertexIndex++)
                    {
                        int modelVertexIndex = mdlMesh.VertexIndexStart + group.Vertices[vertexIndex].OriginalMeshVertexIndex;
                        if (modelVertexIndex < 0 || modelVertexIndex >= mdlModel.VertexCount)
                            throw new InvalidDataException("A VTX vertex points outside its MDL model vertex range.");
                        int sourceVertexIndex = mdlModel.VertexOffset + modelVertexIndex;
                        if (sourceVertexIndex < 0 || sourceVertexIndex >= vertices.Length)
                            throw new InvalidDataException("An MDL model vertex points outside the VVD vertex data.");

                        SourceVertex vertex = vertices[sourceVertexIndex];
                        positions.Add(ConvertVector(vertex.Position) * scale);
                        Vector3 normal = ConvertVector(vertex.Normal).normalized;
                        normals.Add(normal.sqrMagnitude > 0.000001f ? normal : Vector3.up);
                        uvs.Add(new Vector2(vertex.Uv.x, 1f - vertex.Uv.y));

                        SourceEyeDefinition eye = null;
                        if (eyeballs != null && mdlMesh.MaterialType == 1)
                        {
                            int eyeListIndex = mdlModel.EyeStart + mdlMesh.MaterialParam;
                            if (mdlMesh.MaterialParam >= 0 && eyeListIndex < eyeballs.Count) eye = eyeballs[eyeListIndex];
                        }
                        if (eye == null)
                            eye = FindEyeForVertex(mdlMesh.MaterialIndex, vertex.Position, eyeballs);
                        if (eye != null)
                        {
                            Vector3 center = ConvertVector(eye.Org) * scale;
                            Vector3 forward = ConvertVector(eye.Forward).normalized;
                            Vector3 up = ConvertVector(eye.Up).normalized;
                            if (forward.sqrMagnitude < 0.000001f) forward = Vector3.forward;
                            if (up.sqrMagnitude < 0.000001f) up = Vector3.up;
                            eyeData0.Add(new Vector4(center.x, center.y, center.z, Mathf.Max(0.000001f, eye.Radius) * scale));
                            eyeData1.Add(new Vector4(forward.x, forward.y, forward.z, Mathf.Max(0.0001f, eye.IrisScale)));
                            eyeData2.Add(new Vector4(up.x, up.y, up.z, 1f));
                            // y = iris texture width in mesh units (Source's iris projection), 0 if unknown
                            eyeData3.Add(new Vector4(Mathf.Clamp(eye.EyeIndex, 0, 7), Mathf.Max(0f, eye.IrisWidth) * scale, 0f, 1f));
                        }
                        else
                        {
                            eyeData0.Add(Vector4.zero);
                            eyeData1.Add(new Vector4(0f, 0f, 1f, 1f));
                            eyeData2.Add(Vector4.zero);
                            eyeData3.Add(Vector4.zero);
                        }

                        weights.Add(CreateBoneWeight(vertex, boneCount));
                        sourceMeshIndices.Add(meshIndex);
                        sourceVertexIndices.Add(group.Vertices[vertexIndex].OriginalMeshVertexIndex);
                    }

                    if (group.Indices.Count % 3 != 0)
                        throw new InvalidDataException("A VTX strip group has an index count that is not divisible by three.");
                    for (int index = 0; index < group.Indices.Count; index += 3)
                    {
                        int a = group.Indices[index];
                        int b = group.Indices[index + 1];
                        int c = group.Indices[index + 2];
                        if (a >= group.Vertices.Count || b >= group.Vertices.Count || c >= group.Vertices.Count)
                            throw new InvalidDataException("A VTX triangle points outside its strip group vertex range.");
                        // Source-to-Unity axis conversion is a reflection, which already
                        // reverses winding. Keep the VTX index order so faces and VVD normals agree.
                        triangles.Add(groupBase + a);
                        triangles.Add(groupBase + b);
                        triangles.Add(groupBase + c);
                    }
                }

                triangleCount += triangles.Count / 3;
                submeshTriangles.Add(triangles.ToArray());
            }

            if (positions.Count == 0 || triangleCount == 0)
                return new BuiltMesh { TriangleCount = triangleCount };

            Mesh mesh = new Mesh();
            if (positions.Count > 65535)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = positions.ToArray();
            mesh.normals = normals.ToArray();
            mesh.uv = uvs.ToArray();
            if (eyeData0.Count == positions.Count)
            {
                mesh.SetUVs(1, eyeData0);
                mesh.SetUVs(2, eyeData1);
                mesh.SetUVs(3, eyeData2);
                mesh.SetUVs(4, eyeData3);
            }
            mesh.subMeshCount = meshCount;
            for (int i = 0; i < meshCount; i++)
                mesh.SetTriangles(submeshTriangles[i], i, false);
            if (boneCount > 0)
                mesh.boneWeights = weights.ToArray();
            AddBlendShapes(mesh, mdlModel.Meshes, flexDescriptors, sourceMeshIndices, sourceVertexIndices, scale);
            mesh.RecalculateBounds();
            if (mesh.vertexCount > 0)
                mesh.UploadMeshData(false);
            mesh.RecalculateTangents();
            WriteEyeBindFrames(mesh, eyeData3);
            return new BuiltMesh { Mesh = mesh, MaterialIndices = materialIndices, TriangleCount = triangleCount };
        }

        /// <summary>
        /// The eye data in UV1-4 is in bind-pose mesh space, which skinning does not move. Store each eye
        /// vertex's bind-pose normal, tangent and position in UV5-7 so Source/EyeRefract can compare them with
        /// the skinned normal/tangent (rotation) and position derivatives (scale) and follow the head bone,
        /// even when it is moved or scaled (SFM sessions often scale heads x10-x100).
        /// </summary>
        private static void WriteEyeBindFrames(Mesh mesh, List<Vector4> eyeData3)
        {
            if (eyeData3 == null || eyeData3.Count != mesh.vertexCount) return;
            bool any = false;
            for (int i = 0; i < eyeData3.Count && !any; i++) any = eyeData3[i].w > 0.5f;
            if (!any) return;
            Vector3[] positions = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            if (normals.Length != positions.Length || tangents.Length != positions.Length) return;
            List<Vector4> bindNormal = new List<Vector4>(positions.Length);
            List<Vector4> bindTangent = new List<Vector4>(positions.Length);
            List<Vector4> bindPosition = new List<Vector4>(positions.Length);
            for (int i = 0; i < positions.Length; i++)
            {
                float valid = eyeData3[i].w > 0.5f ? 1f : 0f;
                bindNormal.Add(new Vector4(normals[i].x, normals[i].y, normals[i].z, valid));
                bindTangent.Add(new Vector4(tangents[i].x, tangents[i].y, tangents[i].z, 0f));
                bindPosition.Add(new Vector4(positions[i].x, positions[i].y, positions[i].z, 0f));
            }
            mesh.SetUVs(5, bindNormal);
            mesh.SetUVs(6, bindTangent);
            mesh.SetUVs(7, bindPosition);
        }

        private static SourceEyeDefinition FindEyeForVertex(int materialIndex, Vector3 sourceVertexPosition,
            List<SourceEyeDefinition> eyeballs)
        {
            if (eyeballs == null || eyeballs.Count == 0)
                return null;

            SourceEyeDefinition best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < eyeballs.Count; i++)
            {
                SourceEyeDefinition eye = eyeballs[i];
                if (eye.MaterialIndex != materialIndex && eye.IrisMaterialIndex != materialIndex)
                    continue;

                float distance = (sourceVertexPosition - eye.Org).sqrMagnitude;
                if (distance < bestDistance)
                {
                    best = eye;
                    bestDistance = distance;
                }
            }

            if (best != null)
                return best;

            for (int i = 0; i < eyeballs.Count; i++)
            {
                SourceEyeDefinition eye = eyeballs[i];
                float radius = Mathf.Max(0.001f, eye.Radius);
                float distance = (sourceVertexPosition - eye.Org).sqrMagnitude;
                if (distance <= radius * radius * 9f && distance < bestDistance)
                {
                    best = eye;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static int CountEyeVertices(Mesh mesh)
        {
            if (mesh == null)
                return 0;
            List<Vector4> data = new List<Vector4>();
            mesh.GetUVs(1, data);
            int count = 0;
            for (int i = 0; i < data.Count; i++)
                if (data[i].w > 0.000001f) count++;
            return count;
        }

        private static void AddBlendShapes(Mesh mesh, List<SourceMdlMesh> sourceMeshes, List<string> flexDescriptors,
            List<int> sourceMeshIndices, List<int> sourceVertexIndices, float scale)
        {
            Dictionary<int, BlendShapeBuilder> shapes = new Dictionary<int, BlendShapeBuilder>();
            for (int meshIndex = 0; meshIndex < sourceMeshes.Count; meshIndex++)
            {
                List<SourceMdlFlex> sourceFlexes = sourceMeshes[meshIndex].Flexes;
                for (int flexIndex = 0; flexIndex < sourceFlexes.Count; flexIndex++)
                {
                    SourceMdlFlex sourceFlex = sourceFlexes[flexIndex];
                    if (sourceFlex.Vertices.Count == 0)
                        continue;

                    BlendShapeBuilder shape;
                    if (!shapes.TryGetValue(sourceFlex.DescriptorIndex, out shape))
                    {
                        string name = sourceFlex.DescriptorIndex >= 0 && sourceFlex.DescriptorIndex < flexDescriptors.Count
                            ? flexDescriptors[sourceFlex.DescriptorIndex]
                            : null;
                        if (string.IsNullOrWhiteSpace(name))
                            name = "Flex_" + sourceFlex.DescriptorIndex;
                        shape = new BlendShapeBuilder(name);
                        shapes.Add(sourceFlex.DescriptorIndex, shape);
                    }

                    Dictionary<int, SourceFlexVertexDelta> meshDeltas;
                    if (!shape.MeshDeltas.TryGetValue(meshIndex, out meshDeltas))
                    {
                        meshDeltas = new Dictionary<int, SourceFlexVertexDelta>();
                        shape.MeshDeltas.Add(meshIndex, meshDeltas);
                    }
                    bool paired = sourceFlex.PairDescriptorIndex > 0 && sourceFlex.PairDescriptorIndex < flexDescriptors.Count;
                    bool primaryIsRight = !paired || IsPrimaryRightFlex(sourceFlex.DescriptorIndex,
                        sourceFlex.PairDescriptorIndex, flexDescriptors);
                    for (int vertex = 0; vertex < sourceFlex.Vertices.Count; vertex++)
                    {
                        SourceFlexVertexDelta delta = sourceFlex.Vertices[vertex];
                        // Source stores a paired target plus a 0..255 left/right balance per vertex.
                        float sideBalance = delta.Side / 255f;
                        float primaryWeight = paired ? (primaryIsRight ? sideBalance : 1f - sideBalance) : 1f;
                        if (primaryWeight > 0f)
                            AccumulateFlexDelta(meshDeltas, delta, primaryWeight);

                        if (paired)
                        {
                            BlendShapeBuilder pairedShape;
                            if (!shapes.TryGetValue(sourceFlex.PairDescriptorIndex, out pairedShape))
                            {
                                string pairedName = flexDescriptors[sourceFlex.PairDescriptorIndex];
                                if (string.IsNullOrWhiteSpace(pairedName))
                                    pairedName = "Flex_" + sourceFlex.PairDescriptorIndex;
                                pairedShape = new BlendShapeBuilder(pairedName);
                                shapes.Add(sourceFlex.PairDescriptorIndex, pairedShape);
                            }

                            Dictionary<int, SourceFlexVertexDelta> pairedMeshDeltas;
                            if (!pairedShape.MeshDeltas.TryGetValue(meshIndex, out pairedMeshDeltas))
                            {
                                pairedMeshDeltas = new Dictionary<int, SourceFlexVertexDelta>();
                                pairedShape.MeshDeltas.Add(meshIndex, pairedMeshDeltas);
                            }
                            float pairedWeight = 1f - primaryWeight;
                            if (pairedWeight > 0f)
                                AccumulateFlexDelta(pairedMeshDeltas, delta, pairedWeight);
                        }
                    }
                }
            }

            HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<int, BlendShapeBuilder> entry in shapes)
            {
                string shapeName = entry.Value.Name;
                if (!usedNames.Add(shapeName))
                {
                    shapeName += "_" + entry.Key;
                    usedNames.Add(shapeName);
                }

                Vector3[] deltaVertices = new Vector3[mesh.vertexCount];
                Vector3[] deltaNormals = new Vector3[mesh.vertexCount];
                Vector3[] deltaTangents = new Vector3[mesh.vertexCount];
                bool hasDelta = false;
                for (int vertex = 0; vertex < sourceMeshIndices.Count; vertex++)
                {
                    Dictionary<int, SourceFlexVertexDelta> meshDeltas;
                    SourceFlexVertexDelta delta;
                    if (!entry.Value.MeshDeltas.TryGetValue(sourceMeshIndices[vertex], out meshDeltas) ||
                        !meshDeltas.TryGetValue(sourceVertexIndices[vertex], out delta))
                        continue;

                    deltaVertices[vertex] = ConvertVector(delta.Position) * scale;
                    deltaNormals[vertex] = ConvertVector(delta.Normal);
                    hasDelta |= deltaVertices[vertex].sqrMagnitude > 0f || deltaNormals[vertex].sqrMagnitude > 0f;
                }

                if (hasDelta)
                    mesh.AddBlendShapeFrame(shapeName, 100f, deltaVertices, deltaNormals, deltaTangents);
            }
        }

        private static void AccumulateFlexDelta(Dictionary<int, SourceFlexVertexDelta> meshDeltas,
            SourceFlexVertexDelta delta, float weight)
        {
            SourceFlexVertexDelta weighted = new SourceFlexVertexDelta(
                delta.VertexIndex, delta.Position * weight, delta.Normal * weight, delta.Side);
            SourceFlexVertexDelta accumulated;
            if (meshDeltas.TryGetValue(delta.VertexIndex, out accumulated))
            {
                accumulated.Position += weighted.Position;
                accumulated.Normal += weighted.Normal;
                meshDeltas[delta.VertexIndex] = accumulated;
            }
            else
            {
                meshDeltas.Add(delta.VertexIndex, weighted);
            }
        }

        private static bool IsPrimaryRightFlex(int primaryIndex, int pairedIndex, List<string> descriptors)
        {
            string primary = primaryIndex >= 0 && primaryIndex < descriptors.Count ? descriptors[primaryIndex] : "";
            string paired = pairedIndex >= 0 && pairedIndex < descriptors.Count ? descriptors[pairedIndex] : "";
            if (HasMatchingSideSuffix(primary, paired, "right", "left") || HasMatchingSideSuffix(primary, paired, "_r", "_l") ||
                HasMatchingSideSuffix(primary, paired, "r", "l"))
                return true;
            if (HasMatchingSideSuffix(primary, paired, "left", "right") || HasMatchingSideSuffix(primary, paired, "_l", "_r") ||
                HasMatchingSideSuffix(primary, paired, "l", "r"))
                return false;

            // Source's conventional flexpair layout stores the right target first and the left target second.
            return true;
        }

        private static bool HasMatchingSideSuffix(string primary, string paired, string primarySuffix, string pairedSuffix)
        {
            if (string.IsNullOrEmpty(primary) || string.IsNullOrEmpty(paired) ||
                primary.Length <= primarySuffix.Length || paired.Length <= pairedSuffix.Length)
                return false;
            return primary.EndsWith(primarySuffix, StringComparison.OrdinalIgnoreCase) &&
                paired.EndsWith(pairedSuffix, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(primary.Substring(0, primary.Length - primarySuffix.Length),
                    paired.Substring(0, paired.Length - pairedSuffix.Length), StringComparison.OrdinalIgnoreCase);
        }

        private static BoneWeight CreateBoneWeight(SourceVertex vertex, int boneCount)
        {
            float total = 0f;
            int[] indices = new int[3];
            float[] values = new float[3];
            int used = 0;
            for (int i = 0; i < 3; i++)
            {
                int index = (int)vertex.BoneIds[i];
                float weight = vertex.BoneWeights[i];
                if (weight <= 0f || float.IsNaN(weight) || index < 0 || index >= boneCount)
                    continue;

                // Merge duplicate bones and pack the valid weights into the first slots.
                int existing = Array.IndexOf(indices, index, 0, used);
                if (existing >= 0)
                    values[existing] += weight;
                else
                {
                    indices[used] = index;
                    values[used] = weight;
                    used++;
                }
                total += weight;
            }
            if (total <= 0f)
            {
                indices[0] = 0;
                values[0] = 1f;
                total = 1f;
                used = 1;
            }

            // Unity expects the heaviest influence first. When it skins with fewer bones than are
            // stored (Quality > Skin Weights, GPU skinning, VRChat), it keeps only the leading slots,
            // so unsorted weights snap vertices (often fingers) to the wrong bone.
            for (int a = 0; a < used; a++)
                for (int b = a + 1; b < used; b++)
                    if (values[b] > values[a])
                    {
                        float w = values[a]; values[a] = values[b]; values[b] = w;
                        int n = indices[a]; indices[a] = indices[b]; indices[b] = n;
                    }

            return new BoneWeight
            {
                boneIndex0 = indices[0], weight0 = values[0] / total,
                boneIndex1 = indices[1], weight1 = values[1] / total,
                boneIndex2 = indices[2], weight2 = values[2] / total,
                boneIndex3 = 0, weight3 = 0f
            };
        }

        private static Vector3 ConvertVector(Vector3 source)
        {
            // Source 1 uses +X forward, +Y left, +Z up. Unity uses +Z forward, +X right, +Y up.
            return new Vector3(-source.y, source.z, source.x);
        }

        private static Quaternion ConvertQuaternion(Quaternion source)
        {
            float length = Mathf.Sqrt(source.x * source.x + source.y * source.y + source.z * source.z + source.w * source.w);
            if (length < 0.000001f)
                return Quaternion.identity;

            // The Source-to-Unity vector basis includes a reflection. Quaternion axes are
            // pseudovectors, so they transform by determinant(basis) * basis.
            return new Quaternion(source.y / length, -source.z / length, -source.x / length, source.w / length);
        }

        private sealed class BuiltMesh
        {
            public Mesh Mesh;
            public List<int> MaterialIndices = new List<int>();
            public int TriangleCount;
        }

        private sealed class BlendShapeBuilder
        {
            public readonly string Name;
            public readonly Dictionary<int, Dictionary<int, SourceFlexVertexDelta>> MeshDeltas =
                new Dictionary<int, Dictionary<int, SourceFlexVertexDelta>>();

            public BlendShapeBuilder(string name) { Name = name; }
        }
    }

    /// <summary>Copies MDL materials into normal editable .mat assets, then reimports the model to use them.</summary>
    internal sealed class SourceMdlEditableMaterialPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<string> PendingMdlPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool callbackQueued;

        // Increment this whenever the material postprocessing behavior changes so Unity
        // does not keep stale cached imports from an older version of this postprocessor.
        public override uint GetVersion()
        {
            return 2;
        }

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i].Replace('\\', '/');
                if (path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                    path.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                    PendingMdlPaths.Add(path);
            }

            if (PendingMdlPaths.Count == 0 || callbackQueued)
                return;

            callbackQueued = true;
            EditorApplication.delayCall += CreateEditableMaterials;
        }

        private static void CreateEditableMaterials()
        {
            callbackQueued = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                PendingMdlPaths.Clear();
                return;
            }

            string[] mdlPaths = new string[PendingMdlPaths.Count];
            PendingMdlPaths.CopyTo(mdlPaths);
            PendingMdlPaths.Clear();
            bool assetsCreated = false;
            List<string> modelsToReimport = new List<string>();

            for (int i = 0; i < mdlPaths.Length; i++)
            {
                string mdlPath = mdlPaths[i];
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(mdlPath);
                if (model == null)
                    continue;

                string mdlAbsolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", mdlPath));
                SourceMaterialReferences references;
                try
                {
                    references = SourceMaterialReferences.Read(mdlAbsolutePath);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not read material names for " + mdlPath + ": " + exception.Message);
                    continue;
                }

                bool modelNeedsReimport = false;
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                HashSet<Material> seenMaterials = new HashSet<Material>();
                for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    Material[] materials = renderers[rendererIndex].sharedMaterials;
                    for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                    {
                        Material material = materials[materialIndex];
                        if (material == null || !seenMaterials.Add(material))
                            continue;

                        string currentPath = (AssetDatabase.GetAssetPath(material) ?? string.Empty).Replace('\\', '/');
                        if (currentPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string vmtPath = currentPath.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase)
                            ? currentPath
                            : SourceMdlScriptedImporter.FindVmtPath(mdlPath, material.name, references.TextureDirectories);

                        if (!string.IsNullOrEmpty(vmtPath))
                        {
                            bool hadEditableMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                                Path.ChangeExtension(vmtPath, ".mat").Replace('\\', '/')) != null;
                            string editableVmtPath = SourceMaterialImportUtility.EnsureEditableMaterialAsset(vmtPath);
                            if (!string.IsNullOrEmpty(editableVmtPath))
                            {
                                assetsCreated |= !hadEditableMaterial;
                                modelNeedsReimport = true;
                                continue;
                            }
                        }

                        string editableMaterialPath = SourceMdlScriptedImporter.GetEditableModelMaterialPath(mdlPath, material.name);
                        bool hadModelMaterial = !string.IsNullOrEmpty(editableMaterialPath) &&
                            AssetDatabase.LoadAssetAtPath<Material>(editableMaterialPath) != null;
                        string createdPath = SourceMaterialImportUtility.EnsureEditableMaterialAsset(material, editableMaterialPath);
                        if (!string.IsNullOrEmpty(createdPath))
                        {
                            assetsCreated |= !hadModelMaterial;
                            modelNeedsReimport = true;
                        }
                    }
                }

                if (modelNeedsReimport)
                    modelsToReimport.Add(mdlPath);
            }

            if (assetsCreated)
                AssetDatabase.SaveAssets();

            for (int i = 0; i < modelsToReimport.Count; i++)
                AssetDatabase.ImportAsset(modelsToReimport[i], ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }
    }

    internal static class SourceMdlImportMenu
    {
        [MenuItem("Assets/Import MDL...", false, 25)]
        private static void ImportMdl()
        {
            string selectedPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            string initialDirectory = Application.dataPath;
            if (!string.IsNullOrEmpty(selectedPath))
            {
                string selectedAbsolute = Path.GetFullPath(selectedPath);
                if (Directory.Exists(selectedAbsolute))
                    initialDirectory = selectedAbsolute;
                else if (Directory.Exists(Path.GetDirectoryName(selectedAbsolute)))
                    initialDirectory = Path.GetDirectoryName(selectedAbsolute);
            }

            string sourceMdl = EditorUtility.OpenFilePanel("Import Valve Source 1 model", initialDirectory, "mdl");
            if (string.IsNullOrEmpty(sourceMdl))
                return;

            try
            {
                string sourceDirectory = Path.GetDirectoryName(sourceMdl);
                string stem = Path.GetFileNameWithoutExtension(sourceMdl);
                string sourceVvd = Path.Combine(sourceDirectory, stem + ".vvd");
                string sourceVtx = FindSourceVtx(sourceDirectory, stem);
                string sourceAni = Path.Combine(sourceDirectory, stem + ".ani");
                if (!File.Exists(sourceVvd) || !File.Exists(sourceVtx))
                {
                    EditorUtility.DisplayDialog("MDL Importer", "The matching .vvd and .dx90.vtx (or .vtx) files must be beside the .mdl file.", "OK");
                    return;
                }

                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string fullMdl = Path.GetFullPath(sourceMdl);
                string assetPath;
                if (IsInsideProject(fullMdl, projectRoot))
                {
                    assetPath = ToAssetPath(fullMdl, projectRoot);
                }
                else
                {
                    string destinationParent = GetSelectedAssetFolder();
                    string folderName = Sanitize(stem) + "_SourceModel";
                    string destinationFolder = destinationParent.TrimEnd('/', '\\') + "/" + folderName;
                    int suffix = 2;
                    while (Directory.Exists(Path.Combine(projectRoot, destinationFolder.Replace('/', Path.DirectorySeparatorChar))))
                        destinationFolder = destinationParent.TrimEnd('/', '\\') + "/" + folderName + "_" + suffix++;

                    string absoluteDestination = Path.Combine(projectRoot, destinationFolder.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(absoluteDestination);
                    File.Copy(sourceMdl, Path.Combine(absoluteDestination, Path.GetFileName(sourceMdl)));
                    File.Copy(sourceVvd, Path.Combine(absoluteDestination, Path.GetFileName(sourceVvd)));
                    File.Copy(sourceVtx, Path.Combine(absoluteDestination, Path.GetFileName(sourceVtx)));
                    if (File.Exists(sourceAni))
                        File.Copy(sourceAni, Path.Combine(absoluteDestination, Path.GetFileName(sourceAni)));
                    assetPath = destinationFolder + "/" + Path.GetFileName(sourceMdl);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }

                SourceMaterialReferences references = SourceMaterialReferences.Read(sourceMdl);
                string materialSummary = SourceMaterialImportUtility.ImportModelMaterials(sourceMdl, references, Path.GetDirectoryName(assetPath).Replace('\\', '/'));
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                GameObject imported = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (imported == null)
                {
                    EditorUtility.DisplayDialog("MDL Importer", "Unity could not create a model from these files. See the Console for the import error.", "OK");
                    return;
                }

                Selection.activeObject = imported;
                EditorGUIUtility.PingObject(imported);
                EditorUtility.DisplayDialog("MDL Importer", "Imported " + stem + ". " + materialSummary + " Drag its MDL asset into the scene to use it.", "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("MDL Importer", "Could not copy or import the model files.\n\n" + exception.Message, "OK");
            }
        }

        [MenuItem("Assets/Import MDL...", true)]
        private static bool ValidateImportMdl()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        private static string GetSelectedAssetFolder()
        {
            string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(selected))
                return "Assets";
            if (AssetDatabase.IsValidFolder(selected))
                return selected;
            string parent = Path.GetDirectoryName(selected);
            return !string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent) ? parent.Replace('\\', '/') : "Assets";
        }

        private static string FindSourceVtx(string directory, string stem)
        {
            string[] suffixes = { ".dx90.vtx", ".dx80.vtx", ".dx11.vtx", ".sw.vtx", ".vtx" };
            for (int i = 0; i < suffixes.Length; i++)
            {
                string path = Path.Combine(directory, stem + suffixes[i]);
                if (File.Exists(path))
                    return path;
            }
            return Path.Combine(directory, stem + ".vtx");
        }

        private static bool IsInsideProject(string path, string projectRoot)
        {
            string prefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static string ToAssetPath(string fullPath, string projectRoot)
        {
            string relative = fullPath.Substring(projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length + 1);
            return relative.Replace('\\', '/');
        }

        private static string Sanitize(string value)
        {
            foreach (char character in Path.GetInvalidFileNameChars())
                value = value.Replace(character, '_');
            value = value.Trim().TrimEnd('.');
            return string.IsNullOrEmpty(value) ? "SourceModel" : value;
        }
    }

    internal static class SourceMdlFbxExportMenu
    {
        [MenuItem("Assets/Export MDL as FBX...", false, 28)]
        private static void ExportSelectedMdlAsFbx()
        {
            string sourcePath = AssetDatabase.GetAssetPath(Selection.activeObject);
            GameObject sourceModel = Selection.activeObject as GameObject;
            if (sourceModel == null && !string.IsNullOrEmpty(sourcePath))
                sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (sourceModel == null || !string.Equals(Path.GetExtension(sourcePath), ".mdl", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("MDL to FBX", "Select an imported .mdl model asset first.", "OK");
                return;
            }

            MethodInfo exportMethod = FindFbxExportMethod();
            if (exportMethod == null)
            {
                EditorUtility.DisplayDialog("MDL to FBX", "Install Unity's FBX Exporter package (com.unity.formats.fbx) from Package Manager, then try again.", "OK");
                return;
            }

            string suggestedName = Path.GetFileNameWithoutExtension(sourcePath) + ".fbx";
            string destination = EditorUtility.SaveFilePanelInProject("Export MDL as FBX", Path.GetFileNameWithoutExtension(suggestedName), "fbx", "Choose where to save the converted FBX.", Path.GetDirectoryName(sourcePath));
            if (string.IsNullOrEmpty(destination)) return;
            string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", destination));
            try
            {
                object result = exportMethod.Invoke(null, new object[] { absolutePath, sourceModel });
                if (result == null || string.IsNullOrEmpty(result.ToString()))
                    throw new InvalidOperationException("Unity FBX Exporter did not return an output path.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                UnityEngine.Object exported = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(destination);
                if (exported != null) { Selection.activeObject = exported; EditorGUIUtility.PingObject(exported); }
                EditorUtility.DisplayDialog("MDL to FBX", "Created " + destination + ". The FBX asset now uses Unity's standard Model Importer settings.", "OK");
            }
            catch (Exception exception)
            {
                Exception reported = exception is TargetInvocationException && exception.InnerException != null ? exception.InnerException : exception;
                Debug.LogException(reported);
                EditorUtility.DisplayDialog("MDL to FBX", "Could not export this model. See the Console for details.\n\n" + reported.Message, "OK");
            }
        }

        [MenuItem("Assets/Export MDL as FBX...", true)]
        private static bool ValidateExportSelectedMdlAsFbx()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            return !EditorApplication.isPlayingOrWillChangePlaymode &&
                   string.Equals(Path.GetExtension(path), ".mdl", StringComparison.OrdinalIgnoreCase);
        }

        private static MethodInfo FindFbxExportMethod()
        {
            const string typeName = "UnityEditor.Formats.Fbx.Exporter.ModelExporter";
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type exporterType = assemblies[i].GetType(typeName, false);
                if (exporterType == null) continue;
                return exporterType.GetMethod("ExportObject", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(string), typeof(UnityEngine.Object) }, null);
            }
            return null;
        }
    }

    internal static class SourceMdlFormat
    {
        internal static bool IsSupportedVersion(int version)
        {
            return version >= 44 && version <= 49;
        }
    }

    internal sealed class SourceMaterialReferences
    {
        public readonly List<string> MaterialNames = new List<string>();
        public readonly List<string> TextureDirectories = new List<string>();

        public static SourceMaterialReferences Read(string mdlPath)
        {
            LittleEndianData data = new LittleEndianData(File.ReadAllBytes(mdlPath));
            if (data.Length < 220)
                throw new InvalidDataException("The MDL file is truncated: it is too short to contain the Source 1 model header.");
            if (data.ReadFixedString(0, 4) != "IDST")
                throw new InvalidDataException("This is not a Valve Source StudioMDL file (IDST header missing).");
            int version = data.ReadInt32(4);
            if (!SourceMdlFormat.IsSupportedVersion(version))
                throw new InvalidDataException("Unsupported MDL format version " + version + ". This importer supports Source 1 MDL versions 44-49 only; Source 2 and GoldSrc model formats need a matching converter/importer.");
            if (data.ReadUInt32(76) != data.Length)
                throw new InvalidDataException("The MDL header file size does not match the file.");

            int materialCount = data.ReadInt32(204);
            int materialOffset = data.ReadInt32(208);
            int directoryCount = data.ReadInt32(212);
            int directoryOffset = data.ReadInt32(216);
            CheckCount(materialCount, "material");
            CheckCount(directoryCount, "material search directory");
            SourceMaterialReferences result = new SourceMaterialReferences();
            for (int i = 0; i < materialCount; i++)
            {
                int entry = CheckedOffset(data, materialOffset, i, 64, "material");
                int nameOffset = data.ReadInt32(entry);
                result.MaterialNames.Add(nameOffset == 0 ? "SourceMaterial_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset)));
            }
            for (int i = 0; i < directoryCount; i++)
            {
                int entry = CheckedOffset(data, directoryOffset, i, 4, "material search directory");
                int nameOffset = data.ReadInt32(entry);
                if (nameOffset != 0)
                    result.TextureDirectories.Add(data.ReadCStringOrEmpty(nameOffset));
            }
            return result;
        }

        private static void CheckCount(int count, string label)
        {
            if (count < 0 || count > 4096)
                throw new InvalidDataException("The MDL " + label + " count is invalid.");
        }

        private static int CheckedOffset(LittleEndianData data, int offset, int index, int stride, string label)
        {
            long entry = (long)offset + (long)index * stride;
            if (offset < 0 || entry < 0 || entry + stride > data.Length)
                throw new InvalidDataException("The MDL " + label + " table is truncated or invalid.");
            return (int)entry;
        }
    }

    internal sealed class SourceModel
    {
        public string Name;
        public LittleEndianData MdlData;
        public LittleEndianData AnimationData;
        public List<string> MaterialNames = new List<string>();
        public List<string> TextureDirectories = new List<string>();
        public List<string> FlexDescriptors = new List<string>();
        public List<SourceFlexControllerValue> FlexControllers = new List<SourceFlexControllerValue>();
        public List<SourceFlexUiControl> FlexUiControls = new List<SourceFlexUiControl>();
        public List<SourceFlexRule> FlexRules = new List<SourceFlexRule>();
        public List<SourceFlexOperation> FlexOperations = new List<SourceFlexOperation>();
        public List<SourceAnimationDescriptor> Animations = new List<SourceAnimationDescriptor>();
        public List<SourceSequence> Sequences = new List<SourceSequence>();
        public List<SourceAnimationBlock> AnimationBlocks = new List<SourceAnimationBlock>();
        public List<SourceBone> Bones = new List<SourceBone>();
        public List<SourceBodyPart> BodyParts = new List<SourceBodyPart>();
        public List<SourceVtxBodyPart> VtxBodyParts = new List<SourceVtxBodyPart>();
        public List<SourceEyeDefinition> EyeDefinitions = new List<SourceEyeDefinition>();
        public SourceVertex[] Vertices;

        public static SourceModel Read(string mdlPath, string vvdPath, string vtxPath, string aniPath)
        {
            LittleEndianData mdl = new LittleEndianData(File.ReadAllBytes(mdlPath));
            LittleEndianData vvd = new LittleEndianData(File.ReadAllBytes(vvdPath));
            LittleEndianData vtx = new LittleEndianData(File.ReadAllBytes(vtxPath));
            LittleEndianData ani = !string.IsNullOrEmpty(aniPath) && File.Exists(aniPath)
                ? new LittleEndianData(File.ReadAllBytes(aniPath))
                : null;

            if (mdl.Length < 396)
                throw new InvalidDataException("The MDL file is truncated: it is too short to contain the Source 1 model header.");
            if (vvd.Length < 60)
                throw new InvalidDataException("The VVD file is truncated: it is too short to contain the Source 1 vertex header.");
            if (vtx.Length < 36)
                throw new InvalidDataException("The VTX file is truncated: it is too short to contain the Source 1 topology header.");

            if (mdl.ReadFixedString(0, 4) != "IDST")
                throw new InvalidDataException("This is not a Valve Source StudioMDL file (IDST header missing).");
            int version = mdl.ReadInt32(4);
            if (!SourceMdlFormat.IsSupportedVersion(version))
                throw new InvalidDataException("Unsupported MDL format version " + version + ". This importer supports Source 1 MDL versions 44-49 only; Source 2 and GoldSrc model formats need a matching converter/importer.");
            uint checksum = mdl.ReadUInt32(8);
            if (mdl.ReadUInt32(76) != mdl.Length)
                throw new InvalidDataException("The MDL header file size does not match the file.");

            if (vvd.ReadFixedString(0, 4) != "IDSV")
                throw new InvalidDataException("This is not a Valve VVD file (IDSV header missing).");
            int vvdVersion = vvd.ReadInt32(4);
            if (vvdVersion != 4)
                throw new InvalidDataException("Unsupported VVD format version " + vvdVersion + ". This importer requires VVD version 4 to match the Source 1 MDL.");
            if (vvd.ReadUInt32(8) != checksum)
                throw new InvalidDataException("The MDL and VVD checksums do not match.");

            int vtxVersion = vtx.ReadInt32(0);
            if (vtxVersion != 7)
                throw new InvalidDataException("Unsupported VTX format version " + vtxVersion + ". This importer requires VTX version 7 (.dx90.vtx/.dx80.vtx/.dx11.vtx/.sw.vtx or .vtx).");
            if (vtx.ReadUInt32(16) != checksum)
                throw new InvalidDataException("The MDL and VTX checksums do not match.");

            SourceModel result = new SourceModel
            {
                Name = Path.GetFileNameWithoutExtension(mdlPath),
                MdlData = mdl,
                AnimationData = ani
            };
            result.ReadMdl(mdl, ani);
            result.Vertices = ReadVvdVertices(vvd);
            result.VtxBodyParts = ReadVtx(vtx);
            if (result.BodyParts.Count != result.VtxBodyParts.Count)
                throw new InvalidDataException("The MDL and VTX bodypart counts do not match.");
            for (int i = 0; i < result.BodyParts.Count; i++)
                if (result.BodyParts[i].Models.Count != result.VtxBodyParts[i].Models.Count)
                    throw new InvalidDataException("The MDL and VTX model counts do not match in bodypart " + i + ".");
            return result;
        }

        private void ReadMdl(LittleEndianData data, LittleEndianData animationData)
        {
            int boneCount = data.ReadInt32(156);
            int boneOffset = data.ReadInt32(160);
            int textureCount = data.ReadInt32(204);
            int textureOffset = data.ReadInt32(208);
            int textureDirectoryCount = data.ReadInt32(212);
            int textureDirectoryOffset = data.ReadInt32(216);
            int bodyPartCount = data.ReadInt32(232);
            int bodyPartOffset = data.ReadInt32(236);
            int flexDescriptorCount = data.ReadInt32(260);
            int flexDescriptorOffset = data.ReadInt32(264);
            int flexControllerCount = data.ReadInt32(268);
            int flexControllerOffset = data.ReadInt32(272);
            int flexRuleCount = data.ReadInt32(276);
            int flexRuleOffset = data.ReadInt32(280);
            int flexUiCount = data.ReadInt32(384);
            int flexUiOffset = data.ReadInt32(388);
            int animationCount = data.ReadInt32(180);
            int animationOffset = data.ReadInt32(184);
            int sequenceCount = data.ReadInt32(188);
            int sequenceOffset = data.ReadInt32(192);
            int animationBlockCount = data.ReadInt32(352);
            int animationBlockOffset = data.ReadInt32(356);
            int headerFlags = data.ReadInt32(152);
            bool flexesConverted = (headerFlags & 0x00004000) != 0;
            float vertexAnimationScale = flexesConverted && (headerFlags & 0x00200000) != 0
                ? data.ReadSingle(392)
                : 1f / 4096f;
            if (float.IsNaN(vertexAnimationScale) || float.IsInfinity(vertexAnimationScale) || vertexAnimationScale <= 0f)
                throw new InvalidDataException("The MDL vertex animation fixed-point scale is invalid.");
            CheckCount(boneCount, 4096, "bone");
            CheckCount(textureCount, 4096, "material");
            CheckCount(textureDirectoryCount, 4096, "material search directory");
            CheckCount(bodyPartCount, 4096, "bodypart");
            CheckCount(flexDescriptorCount, 65536, "flex descriptor");
            CheckCount(flexControllerCount, 65536, "flex controller");
            CheckCount(flexRuleCount, 65536, "flex rule");
            CheckCount(flexUiCount, 65536, "flex controller UI");
            CheckCount(animationCount, 65536, "animation");
            CheckCount(sequenceCount, 65536, "sequence");
            CheckCount(animationBlockCount, 256, "animation block");

            for (int i = 0; i < flexDescriptorCount; i++)
            {
                int entry = CheckedOffset(data, flexDescriptorOffset, i, 4, "flex descriptor");
                int nameOffset = data.ReadInt32(entry);
                FlexDescriptors.Add(nameOffset == 0 ? "Flex_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset)));
            }

            ReadFlexControls(data, flexControllerCount, flexControllerOffset, flexUiCount, flexUiOffset);
            ReadFlexRules(data, flexRuleCount, flexRuleOffset);
            ReadAnimations(data, animationCount, animationOffset, sequenceCount, sequenceOffset,
                animationBlockCount, animationBlockOffset, boneCount);

            for (int i = 0; i < boneCount; i++)
            {
                int entry = CheckedOffset(data, boneOffset, i, 216, "bone");
                int nameOffset = data.ReadInt32(entry);
                string name = nameOffset == 0 ? "Bone_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset));
                int parent = data.ReadInt32(entry + 4);
                Vector3 position = data.ReadVector3(entry + 32);
                Vector4 quaternion = data.ReadVector4(entry + 44);
                Vector3 rotation = data.ReadVector3(entry + 60);
                Vector3 positionScale = data.ReadVector3(entry + 72);
                Vector3 rotationScale = data.ReadVector3(entry + 84);
                SourceBone bone = new SourceBone(name, parent, position, quaternion, rotation, positionScale, rotationScale);

                // mstudiobone_t.poseToBone (matrix3x4_t at +96, row-major) is the real inverse bind
                // matrix the mesh was skinned with. It is NOT always equal to the inverse of the
                // default pos/quat chain (common on hands/fingers of ported or $definebone'd models).
                Matrix4x4 poseToBone = Matrix4x4.identity;
                for (int row = 0; row < 3; row++)
                    for (int column = 0; column < 4; column++)
                        poseToBone[row, column] = data.ReadSingle(entry + 96 + (row * 4 + column) * 4);
                float det = poseToBone.determinant;
                if (!float.IsNaN(det) && !float.IsInfinity(det) && Mathf.Abs(det) > 1e-4f)
                {
                    bone.PoseToBone = poseToBone;
                    bone.HasPoseToBone = true;
                }
                Bones.Add(bone);
            }

            for (int i = 0; i < textureCount; i++)
            {
                int entry = CheckedOffset(data, textureOffset, i, 64, "material");
                int nameOffset = data.ReadInt32(entry);
                MaterialNames.Add(nameOffset == 0 ? "SourceMaterial_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset)));
            }

            for (int i = 0; i < textureDirectoryCount; i++)
            {
                int entry = CheckedOffset(data, textureDirectoryOffset, i, 4, "material search directory");
                int nameOffset = data.ReadInt32(entry);
                if (nameOffset != 0)
                    TextureDirectories.Add(data.ReadCStringOrEmpty(nameOffset));
            }

            for (int i = 0; i < bodyPartCount; i++)
            {
                int entry = CheckedOffset(data, bodyPartOffset, i, 16, "bodypart");
                int nameOffset = data.ReadInt32(entry);
                int modelCount = data.ReadInt32(entry + 4);
                int modelOffset = data.ReadInt32(entry + 12);
                CheckCount(modelCount, 4096, "model");
                string name = nameOffset == 0 ? "BodyPart_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset));
                SourceBodyPart part = new SourceBodyPart(name);
                for (int modelIndex = 0; modelIndex < modelCount; modelIndex++)
                {
                    int modelEntry = CheckedOffset(data, entry + modelOffset, modelIndex, 148, "model");
                    part.Models.Add(ReadMdlModel(data, modelEntry, FlexDescriptors, EyeDefinitions, flexesConverted, vertexAnimationScale));
                }
                BodyParts.Add(part);
            }

            // studiomdl stores an eyeball's org / up / forward in its bone's space (the engine moves them
            // through the bone every frame in R_StudioEyeballPosition). Everything here works in model
            // space, so bring them there once through the bind pose (inverse of poseToBone).
            foreach (SourceEyeDefinition eye in EyeDefinitions)
            {
                if (eye.BoneIndex < 0 || eye.BoneIndex >= Bones.Count || !Bones[eye.BoneIndex].HasPoseToBone) continue;
                Matrix4x4 boneToPose = Bones[eye.BoneIndex].PoseToBone.inverse;
                eye.Org = boneToPose.MultiplyPoint3x4(eye.Org);
                Vector3 up = boneToPose.MultiplyVector(eye.Up);
                Vector3 forward = boneToPose.MultiplyVector(eye.Forward);
                if (up.sqrMagnitude > 1e-8f) eye.Up = up.normalized;
                if (forward.sqrMagnitude > 1e-8f) eye.Forward = forward.normalized;
            }
        }

        private void ReadFlexControls(LittleEndianData data, int controllerCount, int controllerOffset, int uiCount, int uiOffset)
        {
            for (int i = 0; i < controllerCount; i++)
            {
                int entry = CheckedOffset(data, controllerOffset, i, 20, "flex controller");
                int typeOffset = data.ReadInt32(entry);
                int nameOffset = data.ReadInt32(entry + 4);
                float minimum = data.ReadSingle(entry + 12);
                float maximum = data.ReadSingle(entry + 16);
                string type = typeOffset == 0 ? "" : data.ReadCStringOrEmpty(checked(entry + typeOffset));
                string name = nameOffset == 0 ? "Controller_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset));
                float neutral = Mathf.Abs(maximum - minimum) > 0.000001f
                    ? Mathf.Clamp01((0f - minimum) / (maximum - minimum))
                    : 0f;
                FlexControllers.Add(new SourceFlexControllerValue
                {
                    name = name,
                    type = type,
                    minimum = minimum,
                    maximum = maximum,
                    value = neutral
                });
            }

            for (int i = 0; i < uiCount; i++)
            {
                int entry = CheckedOffset(data, uiOffset, i, 20, "flex controller UI");
                int nameOffset = data.ReadInt32(entry);
                int controller0 = FindFlexController(data, entry, data.ReadInt32(entry + 4), controllerOffset, controllerCount);
                int controller1 = FindFlexController(data, entry, data.ReadInt32(entry + 8), controllerOffset, controllerCount);
                int controller2 = FindFlexController(data, entry, data.ReadInt32(entry + 12), controllerOffset, controllerCount);
                byte remapType = data.ReadByte(entry + 16);
                bool stereo = data.ReadByte(entry + 17) != 0;
                if (controller0 < 0 || (stereo && controller1 < 0))
                    continue;
                string name = nameOffset == 0 ? "Control_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset));
                string type = controller0 < FlexControllers.Count ? FlexControllers[controller0].type : "";
                FlexUiControls.Add(new SourceFlexUiControl
                {
                    name = name,
                    category = FlexCategory(type),
                    leftController = controller0,
                    rightController = stereo ? controller1 : -1,
                    nWayValueController = remapType == 2 ? controller2 : -1,
                    remapType = remapType,
                    leftValue = DefaultControllerValue(controller0),
                    rightValue = stereo ? DefaultControllerValue(controller1) : 0f,
                    nWayValue = remapType == 2 && controller2 >= 0 ? DefaultControllerValue(controller2) : 0f
                });
            }

            // A few older compilers omit the optional UI table. Preserve the named controller
            // sliders in that case; table-backed models retain their stereo pairings above.
            if (FlexUiControls.Count == 0)
            {
                for (int i = 0; i < FlexControllers.Count; i++)
                {
                    SourceFlexControllerValue controller = FlexControllers[i];
                    FlexUiControls.Add(new SourceFlexUiControl
                    {
                        name = controller.name,
                        category = FlexCategory(controller.type),
                        leftController = i,
                        rightController = -1,
                        nWayValueController = -1,
                        leftValue = DefaultControllerValue(i)
                    });
                }
            }
        }

        private float DefaultControllerValue(int controllerIndex)
        {
            if (controllerIndex < 0 || controllerIndex >= FlexControllers.Count)
                return 0f;
            SourceFlexControllerValue controller = FlexControllers[controllerIndex];
            return Mathf.Abs(controller.maximum - controller.minimum) > 0.000001f
                ? Mathf.Clamp01((0f - controller.minimum) / (controller.maximum - controller.minimum))
                : 0f;
        }

        private static int FindFlexController(LittleEndianData data, int uiEntry, int relativeOffset, int tableOffset, int count)
        {
            if (relativeOffset == 0 || count == 0)
                return -1;
            long controllerEntry = (long)uiEntry + relativeOffset;
            long relativeToTable = controllerEntry - tableOffset;
            if (relativeToTable < 0 || relativeToTable % 20 != 0)
                return -1;
            int index = (int)(relativeToTable / 20);
            return index >= 0 && index < count ? index : -1;
        }

        private static string FlexCategory(string type)
        {
            switch ((type ?? "").ToLowerInvariant())
            {
                case "eyes":
                case "eyelid": return "Eyes";
                case "brow": return "Upper Face";
                case "nose": return "Mid Face";
                case "mouth":
                case "phoneme": return "Lower Face";
                case "head": return "Head";
                case "body":
                case "chest": return "Body";
                case "gesture": return "Gesture";
                default: return string.IsNullOrEmpty(type) ? "Other" : type;
            }
        }

        private void ReadFlexRules(LittleEndianData data, int ruleCount, int ruleOffset)
        {
            for (int i = 0; i < ruleCount; i++)
            {
                int entry = CheckedOffset(data, ruleOffset, i, 12, "flex rule");
                int descriptor = data.ReadInt32(entry);
                int operationCount = data.ReadInt32(entry + 4);
                int operationOffset = data.ReadInt32(entry + 8);
                CheckCount(operationCount, 4096, "flex rule operation");
                int start = FlexOperations.Count;
                for (int operation = 0; operation < operationCount; operation++)
                {
                    int opEntry = CheckedOffset(data, entry + operationOffset, operation, 8, "flex rule operation");
                    int opcode = data.ReadInt32(opEntry);
                    float operand = data.ReadSingle(opEntry + 4);
                    int index = data.ReadInt32(opEntry + 4);
                    FlexOperations.Add(new SourceFlexOperation(opcode, index, operand));
                }
                FlexRules.Add(new SourceFlexRule
                {
                    descriptorIndex = descriptor,
                    operationStart = start,
                    operationCount = operationCount
                });
            }
        }

        private void ReadAnimations(LittleEndianData data, int animationCount, int animationOffset,
            int sequenceCount, int sequenceOffset, int animationBlockCount, int animationBlockOffset, int boneCount)
        {
            for (int i = 0; i < animationBlockCount; i++)
            {
                int entry = CheckedOffset(data, animationBlockOffset, i, 8, "animation block");
                AnimationBlocks.Add(new SourceAnimationBlock(data.ReadInt32(entry), data.ReadInt32(entry + 4)));
            }

            for (int i = 0; i < animationCount; i++)
            {
                int entry = CheckedOffset(data, animationOffset, i, 100, "animation descriptor");
                int nameOffset = data.ReadInt32(entry + 4);
                Animations.Add(new SourceAnimationDescriptor
                {
                    Name = nameOffset == 0 ? "Animation_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset)),
                    Fps = data.ReadSingle(entry + 8),
                    Flags = data.ReadInt32(entry + 12),
                    FrameCount = data.ReadInt32(entry + 16),
                    AnimationBlock = data.ReadInt32(entry + 52),
                    AnimationIndex = data.ReadInt32(entry + 56),
                    SectionIndex = data.ReadInt32(entry + 80),
                    SectionFrames = data.ReadInt32(entry + 84),
                    EntryOffset = entry
                });

                SourceAnimationDescriptor descriptor = Animations[Animations.Count - 1];
                if (descriptor.SectionFrames > 0 && descriptor.SectionIndex != 0)
                {
                    int sectionCount = descriptor.FrameCount / descriptor.SectionFrames + 2;
                    CheckCount(sectionCount, 65536, "animation section");
                    for (int section = 0; section < sectionCount; section++)
                    {
                        int sectionEntry = CheckedOffset(data, entry + descriptor.SectionIndex, section, 8, "animation section");
                        descriptor.Sections.Add(new SourceAnimationSection(data.ReadInt32(sectionEntry), data.ReadInt32(sectionEntry + 4)));
                    }
                }
            }

            for (int i = 0; i < sequenceCount; i++)
            {
                int entry = CheckedOffset(data, sequenceOffset, i, 212, "sequence descriptor");
                int nameOffset = data.ReadInt32(entry + 4);
                int blendCount = data.ReadInt32(entry + 56);
                int blendOffset = data.ReadInt32(entry + 60);
                CheckCount(blendCount, 4096, "sequence animation blend");
                SourceSequence sequence = new SourceSequence
                {
                    Name = nameOffset == 0 ? "Sequence_" + i : data.ReadCStringOrEmpty(checked(entry + nameOffset)),
                    Flags = data.ReadInt32(entry + 12),
                    HasAutoLayers = data.ReadInt32(entry + 148) > 0
                };
                int weightListOffset = data.ReadInt32(entry + 156);
                for (int bone = 0; bone < boneCount; bone++)
                    sequence.BoneWeights.Add(weightListOffset == 0 ? 1f : data.ReadSingle(CheckedOffset(data, entry + weightListOffset, bone, 4, "sequence bone weight")));
                if (blendCount > 0 && blendOffset != 0)
                {
                    for (int blend = 0; blend < blendCount; blend++)
                    {
                        int blendEntry = CheckedOffset(data, entry + blendOffset, blend, 2, "sequence animation reference");
                        sequence.AnimationIndices.Add(data.ReadInt16(blendEntry));
                    }
                }
                Sequences.Add(sequence);
            }
        }

        private static SourceMdlModel ReadMdlModel(LittleEndianData data, int entry, List<string> flexDescriptors, List<SourceEyeDefinition> eyeDefinitions, bool flexesConverted, float vertexAnimationScale)
        {
            string name = data.ReadFixedString(entry, 64);
            int meshCount = data.ReadInt32(entry + 72);
            int meshOffset = data.ReadInt32(entry + 76);
            int vertexCount = data.ReadInt32(entry + 80);
            uint vertexOffsetBytes = data.ReadUInt32(entry + 84);
            CheckCount(meshCount, 16384, "mesh");
            if (vertexOffsetBytes % 48 != 0)
                throw new InvalidDataException("An MDL model vertex offset is not aligned to a Source VVD vertex.");

            SourceMdlModel model = new SourceMdlModel
            {
                Name = name,
                VertexCount = vertexCount,
                VertexOffset = checked((int)(vertexOffsetBytes / 48))
            };

            // Source 1 model records store numeyeballs at +100 and eyeballindex at +104.
            // The Source 1 mstudioeyeball_t record is 172 bytes.
            // Its fields are: name, bone, org, zOffset, radius, up, forward, texture,
            // unused1, irisScale, unused2, eyelid/flex data, and trailing unused bytes.
            model.EyeStart = eyeDefinitions.Count;
            int eyeballCount = data.ReadInt32(entry + 100);
            int eyeballOffset = data.ReadInt32(entry + 104);
            CheckCount(eyeballCount, 64, "eyeball");
            if (eyeballCount > 0)
            {
                if (eyeballOffset == 0)
                    throw new InvalidDataException("The model declares eyeballs but has no eyeball table offset.");

                const int EyeStride = 172;
                for (int eyeIndex = 0; eyeIndex < eyeballCount; eyeIndex++)
                {
                    int eyeEntry = CheckedOffset(data, entry + eyeballOffset, eyeIndex, EyeStride, "eyeball");
                    int eyeNameOffset = data.ReadInt32(eyeEntry);
                    int boneIndex = data.ReadInt32(eyeEntry + 4);
                    Vector3 org = data.ReadVector3(eyeEntry + 8);
                    float radius = data.ReadSingle(eyeEntry + 24);
                    Vector3 up = data.ReadVector3(eyeEntry + 28);
                    Vector3 forward = data.ReadVector3(eyeEntry + 40);
                    int materialIndex = data.ReadInt32(eyeEntry + 52);
                    // Source 1 has no separate iris material index in mstudioeyeball_t.
                    // The value at +56 is unused; +60 is irisScale.
                    int irisMaterialIndex = -1;
                    float irisScale = data.ReadSingle(eyeEntry + 60);
                    float zOffset = data.ReadSingle(eyeEntry + 20);

                    SourceEyeDefinition eye = new SourceEyeDefinition
                    {
                        EyeIndex = eyeIndex,
                        Name = eyeNameOffset == 0 ? "Eye_" + eyeIndex : data.ReadCStringOrEmpty(checked(eyeEntry + eyeNameOffset)),
                        BoneIndex = boneIndex,
                        Org = org,
                        Radius = radius,
                        Up = up,
                        Forward = forward,
                        MaterialIndex = materialIndex,
                        IrisMaterialIndex = irisMaterialIndex,
                        IrisScale = irisScale,
                        // Source projects the iris texture across 1 / iris_scale + zoffset units
                        IrisWidth = irisScale > 0f && !float.IsInfinity(1f / irisScale) ? 1f / irisScale + zOffset : 0f
                    };

                    eyeDefinitions.Add(eye);
                }
            }

            for (int i = 0; i < meshCount; i++)
            {
                int meshEntry = CheckedOffset(data, entry + meshOffset, i, 116, "mesh");
                int materialIndex = data.ReadInt32(meshEntry);
                int vertexIndexStart = data.ReadInt32(meshEntry + 12);
                int meshVertexCount = data.ReadInt32(meshEntry + 8);
                int flexCount = data.ReadInt32(meshEntry + 16);
                int flexOffset = data.ReadInt32(meshEntry + 20);
                CheckCount(meshVertexCount, 2000000, "mesh vertex");
                CheckCount(flexCount, 16384, "mesh flex");
                if (flexCount > 0 && flexOffset == 0)
                    throw new InvalidDataException("An MDL mesh has flexes but no flex table offset.");

                List<SourceMdlFlex> flexes = new List<SourceMdlFlex>(flexCount);
                for (int flexIndex = 0; flexIndex < flexCount; flexIndex++)
                {
                    int flexEntry = CheckedOffset(data, meshEntry + flexOffset, flexIndex, 60, "mesh flex");
                    int descriptorIndex = data.ReadInt32(flexEntry);
                    if (descriptorIndex < 0 || descriptorIndex >= flexDescriptors.Count)
                        throw new InvalidDataException("An MDL mesh flex points to an invalid descriptor.");
                    int pairDescriptorIndex = data.ReadInt32(flexEntry + 28);
                    if (pairDescriptorIndex < 0 || pairDescriptorIndex >= flexDescriptors.Count)
                        throw new InvalidDataException("An MDL mesh flex points to an invalid paired descriptor.");
                    int flexVertexCount = data.ReadInt32(flexEntry + 20);
                    int flexVertexOffset = data.ReadInt32(flexEntry + 24);
                    byte vertexAnimationType = data.ReadByte(flexEntry + 32);
                    CheckCount(flexVertexCount, 2000000, "flex vertex animation");
                    if (vertexAnimationType > 1)
                        throw new InvalidDataException("An MDL mesh flex uses an unsupported vertex animation type.");
                    int vertexAnimationStride = vertexAnimationType == 1 ? 18 : 16;
                    if (flexVertexCount > 0 && flexVertexOffset == 0)
                        throw new InvalidDataException("An MDL flex has vertices but no vertex animation offset.");

                    SourceMdlFlex flex = new SourceMdlFlex(descriptorIndex, pairDescriptorIndex);
                    int flexVertexData = flexEntry + flexVertexOffset;
                    for (int flexVertexIndex = 0; flexVertexIndex < flexVertexCount; flexVertexIndex++)
                    {
                        int vertexEntry = CheckedOffset(data, flexVertexData, flexVertexIndex, vertexAnimationStride, "flex vertex animation");
                        int sourceVertexIndex = data.ReadUInt16(vertexEntry);
                        if (sourceVertexIndex >= meshVertexCount)
                            throw new InvalidDataException("An MDL flex vertex points outside its mesh vertex range.");
                        Vector3 positionDelta;
                        Vector3 normalDelta;
                        if (flexesConverted)
                        {
                            positionDelta = new Vector3(
                                data.ReadInt16(vertexEntry + 4) * vertexAnimationScale,
                                data.ReadInt16(vertexEntry + 6) * vertexAnimationScale,
                                data.ReadInt16(vertexEntry + 8) * vertexAnimationScale);
                            normalDelta = new Vector3(
                                data.ReadInt16(vertexEntry + 10) * vertexAnimationScale,
                                data.ReadInt16(vertexEntry + 12) * vertexAnimationScale,
                                data.ReadInt16(vertexEntry + 14) * vertexAnimationScale);
                        }
                        else
                        {
                            positionDelta = new Vector3(
                                data.ReadHalf(vertexEntry + 4), data.ReadHalf(vertexEntry + 6), data.ReadHalf(vertexEntry + 8));
                            normalDelta = new Vector3(
                                data.ReadHalf(vertexEntry + 10), data.ReadHalf(vertexEntry + 12), data.ReadHalf(vertexEntry + 14));
                        }
                        if (float.IsNaN(positionDelta.x) || float.IsNaN(positionDelta.y) || float.IsNaN(positionDelta.z) ||
                            float.IsInfinity(positionDelta.x) || float.IsInfinity(positionDelta.y) || float.IsInfinity(positionDelta.z) ||
                            float.IsNaN(normalDelta.x) || float.IsNaN(normalDelta.y) || float.IsNaN(normalDelta.z) ||
                            float.IsInfinity(normalDelta.x) || float.IsInfinity(normalDelta.y) || float.IsInfinity(normalDelta.z))
                            throw new InvalidDataException("An MDL flex contains a non-finite vertex delta.");
                        byte side = data.ReadByte(vertexEntry + 3);
                        flex.Vertices.Add(new SourceFlexVertexDelta(sourceVertexIndex, positionDelta, normalDelta, side));
                    }
                    flexes.Add(flex);
                }
                // Source binds an eyeball mesh by materialtype 1 + materialparam (the eyeball index); the
                // eyeball's own "texture" field is not reliable (often just the face material).
                int meshMaterialType = data.ReadInt32(meshEntry + 24);
                int meshMaterialParam = data.ReadInt32(meshEntry + 28);
                model.Meshes.Add(new SourceMdlMesh(materialIndex, vertexIndexStart, flexes)
                {
                    MaterialType = meshMaterialType,
                    MaterialParam = meshMaterialParam
                });
                // the eye mesh's material is the eyeball's real material (rigs find eye renderers by it)
                if (meshMaterialType == 1 && meshMaterialParam >= 0 && model.EyeStart + meshMaterialParam < eyeDefinitions.Count)
                    eyeDefinitions[model.EyeStart + meshMaterialParam].MaterialIndex = materialIndex;
            }
            return model;
        }

        private static SourceVertex[] ReadVvdVertices(LittleEndianData data)
        {
            int lodCount = data.ReadInt32(12);
            int vertexCount = data.ReadInt32(16);
            int fixupCount = data.ReadInt32(48);
            int fixupOffset = data.ReadInt32(52);
            int vertexOffset = data.ReadInt32(56);
            CheckCount(lodCount, 8, "VVD LOD");
            CheckCount(vertexCount, 2000000, "VVD vertex");
            CheckCount(fixupCount, 2000000, "VVD fixup");

            SourceVertex[] raw = new SourceVertex[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                int entry = CheckedOffset(data, vertexOffset, i, 48, "VVD vertex");
                // mstudioboneweight_t: float weight[3], char bone[3], byte numbones.
                // Slots at or past numbones can hold stale data; Source ignores them, so do we.
                int boneSlots = Mathf.Clamp(data.ReadByte(entry + 15), 1, 3);
                Vector3 boneWeights = new Vector3(data.ReadSingle(entry), data.ReadSingle(entry + 4), data.ReadSingle(entry + 8));
                for (int slot = boneSlots; slot < 3; slot++)
                    boneWeights[slot] = 0f;
                raw[i] = new SourceVertex(
                    new Vector3(data.ReadSingle(entry + 16), data.ReadSingle(entry + 20), data.ReadSingle(entry + 24)),
                    new Vector3(data.ReadSingle(entry + 28), data.ReadSingle(entry + 32), data.ReadSingle(entry + 36)),
                    new Vector2(data.ReadSingle(entry + 40), data.ReadSingle(entry + 44)),
                    boneWeights,
                    new Vector3(data.ReadByte(entry + 12), data.ReadByte(entry + 13), data.ReadByte(entry + 14)));
            }

            if (fixupCount == 0)
                return raw;

            List<SourceVertex> reordered = new List<SourceVertex>(vertexCount);
            for (int i = 0; i < fixupCount; i++)
            {
                int entry = CheckedOffset(data, fixupOffset, i, 12, "VVD fixup");
                int lod = data.ReadInt32(entry);
                int sourceIndex = data.ReadInt32(entry + 4);
                int count = data.ReadInt32(entry + 8);

                // Source's Studio_LoadVertexes(rootLOD = 0) keeps every fixup
                // whose LOD is >= 0. The old importer incorrectly kept only
                // LOD 0 fixups, which made valid multi-LOD VVD files fail with:
                // "VVD LOD 0 fixup data does not match its declared vertex count."
                //
                // Keep all non-negative fixups for the full-detail import.
                // A few third-party Source models contain a fixup LOD value
                // outside numLODs; Valve's loader still uses the fixup entry,
                // so don't discard it here.
                if (lod < 0)
                    continue;

                if (sourceIndex < 0 || count < 0 || sourceIndex > raw.Length - count)
                    throw new InvalidDataException("A VVD fixup points outside the vertex data.");

                for (int vertexIndex = 0; vertexIndex < count; vertexIndex++)
                    reordered.Add(raw[sourceIndex + vertexIndex]);
            }
            if (reordered.Count != vertexCount)
            {
                throw new InvalidDataException(
                    "The VVD fixup table is inconsistent with numLODVertexes[0]. " +
                    "Expected " + vertexCount + " vertices after applying all fixups, but got " +
                    reordered.Count + ". The MDL/VVD pair may be mismatched or the VVD may be damaged.");
            }

            return reordered.ToArray();
        }

        private static List<SourceVtxBodyPart> ReadVtx(LittleEndianData data)
        {
            uint checksum = data.ReadUInt32(16);
            int bodyPartCount = data.ReadInt32(28);
            int bodyPartOffset = data.ReadInt32(32);
            CheckCount(bodyPartCount, 4096, "VTX bodypart");
            if (checksum == 0)
                throw new InvalidDataException("The VTX checksum is invalid.");

            // VTX v7 comes in two layouts: Valve's original (25-byte strip groups, 27-byte strips) and the
            // one written by newer studiomdl builds (SFM, L4D2+, most Workshop models) which appends
            // topology fields (33-byte strip groups, 35-byte strips). The layout is per file, so detect it
            // once over every mesh instead of guessing per mesh; reading strips with the wrong stride is
            // what tore arms off and shredded hair on many models.
            int fileGroupSize, fileStripSize;
            bool layoutKnown = DetectVtxLayout(data, bodyPartCount, bodyPartOffset, out fileGroupSize, out fileStripSize);

            List<SourceVtxBodyPart> bodyParts = new List<SourceVtxBodyPart>(bodyPartCount);
            for (int bodyPartIndex = 0; bodyPartIndex < bodyPartCount; bodyPartIndex++)
            {
                int bodyPartEntry = CheckedOffset(data, bodyPartOffset, bodyPartIndex, 8, "VTX bodypart");
                int modelCount = data.ReadInt32(bodyPartEntry);
                int modelOffset = data.ReadInt32(bodyPartEntry + 4);
                CheckCount(modelCount, 4096, "VTX model");
                SourceVtxBodyPart bodyPart = new SourceVtxBodyPart();
                for (int modelIndex = 0; modelIndex < modelCount; modelIndex++)
                {
                    int modelEntry = CheckedOffset(data, bodyPartEntry + modelOffset, modelIndex, 8, "VTX model");
                    int lodCount = data.ReadInt32(modelEntry);
                    int lodOffset = data.ReadInt32(modelEntry + 4);
                    if (lodCount <= 0)
                    {
                        bodyPart.Models.Add(new SourceVtxModel());
                        continue;
                    }
                    CheckCount(lodCount, 8, "VTX LOD");
                    SourceVtxModel model = new SourceVtxModel();
                    for (int lodIndex = 0; lodIndex < lodCount; lodIndex++)
                    {
                        int lodEntry = CheckedOffset(data, modelEntry + lodOffset, lodIndex, 12, "VTX LOD");
                        int meshCount = data.ReadInt32(lodEntry);
                        int meshOffset = data.ReadInt32(lodEntry + 4);
                        CheckCount(meshCount, 16384, "VTX mesh");
                        List<SourceVtxMesh> lodMeshes = new List<SourceVtxMesh>(meshCount);
                        for (int meshIndex = 0; meshIndex < meshCount; meshIndex++)
                        {
                            int meshEntry = CheckedOffset(data, lodEntry + meshOffset, meshIndex, 9, "VTX mesh");
                            int stripGroupCount = data.ReadInt32(meshEntry);
                            int stripGroupOffset = data.ReadInt32(meshEntry + 4);
                            CheckCount(stripGroupCount, 16384, "VTX strip group");
                            SourceVtxMesh mesh = new SourceVtxMesh();
                            int stripGroupHeaderSize = layoutKnown
                                ? fileGroupSize
                                : ResolveVtxStripGroupHeaderSize(data, meshEntry + stripGroupOffset, stripGroupCount);
                            int stripHeaderSize = layoutKnown ? fileStripSize : (stripGroupHeaderSize == 33 ? 35 : 27);
                            for (int groupIndex = 0; groupIndex < stripGroupCount; groupIndex++)
                            {
                                int groupEntry = CheckedOffset(data, meshEntry + stripGroupOffset, groupIndex, stripGroupHeaderSize, "VTX strip group");
                                mesh.StripGroups.Add(ReadVtxStripGroup(data, groupEntry, stripHeaderSize));
                            }
                            lodMeshes.Add(mesh);
                        }
                        model.LodMeshes.Add(lodMeshes);
                    }
                    bodyPart.Models.Add(model);
                }
                bodyParts.Add(bodyPart);
            }
            return bodyParts;
        }

        private static int ResolveVtxStripGroupHeaderSize(LittleEndianData data, int groupStart, int groupCount)
        {
            // The original VTX v7 header is 25 bytes. Some later Source branches append
            // topology-index count/offset fields, making the header 33 bytes while keeping
            // the same file version. A single group has no stride ambiguity.
            if (groupCount <= 1)
                return 25;

            bool originalLayoutValid = IsVtxStripGroupLayoutValid(data, groupStart, groupCount, 25);
            bool topologyLayoutValid = IsVtxStripGroupLayoutValid(data, groupStart, groupCount, 33);
            if (topologyLayoutValid && (!originalLayoutValid || HasVtxTopologyEndMarker(data, groupStart, groupCount)))
                return 33;
            if (originalLayoutValid)
                return 25;
            if (topologyLayoutValid)
                return 33;
            throw new InvalidDataException("The VTX strip group table does not match a supported VTX v7 layout.");
        }

        private static bool IsVtxStripGroupLayoutValid(LittleEndianData data, int groupStart, int groupCount, int headerSize)
        {
            try
            {
                for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
                {
                    int entry = CheckedOffset(data, groupStart, groupIndex, headerSize, "VTX strip group");
                    int vertexCount = data.ReadInt32(entry);
                    int vertexOffset = data.ReadInt32(entry + 4);
                    int indexCount = data.ReadInt32(entry + 8);
                    int indexOffset = data.ReadInt32(entry + 12);
                    int stripCount = data.ReadInt32(entry + 16);
                    int stripOffset = data.ReadInt32(entry + 20);
                    CheckCount(vertexCount, 2000000, "VTX vertex");
                    CheckCount(indexCount, 6000000, "VTX index");
                    CheckCount(stripCount, 16384, "VTX strip");

                    if (vertexCount > 0 && !RangeFits(entry + (long)vertexOffset, (long)vertexCount * 9, data.Length))
                        return false;
                    if (indexCount > 0 && !RangeFits(entry + (long)indexOffset, (long)indexCount * 2, data.Length))
                        return false;
                    if (stripCount == 0)
                    {
                        if (indexCount % 3 != 0)
                            return false;
                        continue;
                    }

                    if (!RangeFits(entry + (long)stripOffset, (long)stripCount * 27, data.Length))
                        return false;
                    int stripData = entry + stripOffset;
                    for (int stripIndex = 0; stripIndex < stripCount; stripIndex++)
                    {
                        int strip = CheckedOffset(data, stripData, stripIndex, headerSize == 33 ? 35 : 27, "VTX strip");
                        int stripIndices = data.ReadInt32(strip);
                        int stripIndexStart = data.ReadInt32(strip + 4);
                        byte flags = data.ReadByte(strip + 18);
                        if (stripIndices < 0 || stripIndexStart < 0 || stripIndexStart > indexCount - stripIndices)
                            return false;
                        if (stripIndices == 0)
                            continue;

                        if (VtxStripIsTriangleList(flags, stripIndices) && stripIndices % 3 != 0)
                            return false;
                    }
                }
                return true;
            }
            catch (InvalidDataException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private static bool HasVtxTopologyEndMarker(LittleEndianData data, int groupStart, int groupCount)
        {
            for (int groupIndex = 0; groupIndex < groupCount; groupIndex++)
            {
                int entry = CheckedOffset(data, groupStart, groupIndex, 33, "VTX strip group");
                int topologyIndexCount = data.ReadInt32(entry + 25);
                int topologyOffset = data.ReadInt32(entry + 29);
                if (topologyIndexCount == 0 && topologyOffset >= 0 && (long)entry + topologyOffset == data.Length)
                    return true;
            }
            return false;
        }

        private static bool RangeFits(long start, long length, int dataLength)
        {
            return start >= 0 && length >= 0 && start <= dataLength && start + length <= dataLength;
        }

        /// <summary>
        /// Picks the VTX header layout that makes every strip group and strip in the file self-consistent
        /// (strips tile the group's index and vertex ranges in order, each marked list or strip).
        /// </summary>
        private static bool DetectVtxLayout(LittleEndianData data, int bodyPartCount, int bodyPartOffset, out int groupSize, out int stripSize)
        {
            int[][] layouts = { new[] { 25, 27 }, new[] { 33, 35 } };
            bool[] valid = new bool[layouts.Length];
            for (int l = 0; l < layouts.Length; l++)
                valid[l] = VtxLayoutFits(data, bodyPartCount, bodyPartOffset, layouts[l][0], layouts[l][1], true);
            if (!valid[0] && !valid[1])
            {
                // Some compilers leave the list/strip flag unset. Retry without requiring it; the
                // in-order tiling of index and vertex ranges still pins down the right stride.
                for (int l = 0; l < layouts.Length; l++)
                    valid[l] = VtxLayoutFits(data, bodyPartCount, bodyPartOffset, layouts[l][0], layouts[l][1], false);
            }

            int pick = valid[0] ? 0 : valid[1] ? 1 : -1;
            groupSize = pick >= 0 ? layouts[pick][0] : 25;
            stripSize = pick >= 0 ? layouts[pick][1] : 27;
            return pick >= 0;
        }

        private static bool VtxLayoutFits(LittleEndianData data, int bodyPartCount, int bodyPartOffset, int groupSize, int stripSize, bool strictFlags)
        {
            try
            {
                for (int b = 0; b < bodyPartCount; b++)
                {
                    int bodyPart = CheckedOffset(data, bodyPartOffset, b, 8, "VTX bodypart");
                    int modelCount = data.ReadInt32(bodyPart);
                    for (int m = 0; m < modelCount; m++)
                    {
                        int model = CheckedOffset(data, bodyPart + data.ReadInt32(bodyPart + 4), m, 8, "VTX model");
                        int lodCount = data.ReadInt32(model);
                        for (int l = 0; l < lodCount; l++)
                        {
                            int lod = CheckedOffset(data, model + data.ReadInt32(model + 4), l, 12, "VTX LOD");
                            int meshCount = data.ReadInt32(lod);
                            for (int k = 0; k < meshCount; k++)
                            {
                                int mesh = CheckedOffset(data, lod + data.ReadInt32(lod + 4), k, 9, "VTX mesh");
                                int groupCount = data.ReadInt32(mesh);
                                int groupStart = mesh + data.ReadInt32(mesh + 4);
                                for (int g = 0; g < groupCount; g++)
                                    if (!VtxStripGroupFits(data, CheckedOffset(data, groupStart, g, groupSize, "VTX strip group"), stripSize, strictFlags))
                                        return false;
                            }
                        }
                    }
                }
                return true;
            }
            catch (InvalidDataException) { return false; }
            catch (OverflowException) { return false; }
            catch (ArgumentOutOfRangeException) { return false; }
            catch (IndexOutOfRangeException) { return false; }
        }

        private static bool VtxStripGroupFits(LittleEndianData data, int group, int stripSize, bool strictFlags)
        {
            int vertexCount = data.ReadInt32(group);
            int indexCount = data.ReadInt32(group + 8);
            int stripCount = data.ReadInt32(group + 16);
            int stripOffset = data.ReadInt32(group + 20);
            if (vertexCount < 0 || indexCount < 0 || stripCount < 0 || stripCount > 16384)
                return false;
            if (stripCount == 0)
                return indexCount % 3 == 0;
            int expectedIndex = 0, expectedVertex = 0;
            for (int s = 0; s < stripCount; s++)
            {
                int strip = CheckedOffset(data, group + stripOffset, s, stripSize, "VTX strip");
                int count = data.ReadInt32(strip);
                int indexStart = data.ReadInt32(strip + 4);
                int stripVertices = data.ReadInt32(strip + 8);
                int vertexStart = data.ReadInt32(strip + 12);
                int kind = data.ReadByte(strip + 18) & 0x03;
                if (count < 0 || indexStart != expectedIndex || vertexStart != expectedVertex || (strictFlags && (kind == 0 || kind == 3)))
                    return false;
                expectedIndex += count;
                expectedVertex += stripVertices;
            }
            return expectedIndex == indexCount && expectedVertex <= vertexCount;
        }

        private static SourceStripGroup ReadVtxStripGroup(LittleEndianData data, int entry, int stripHeaderSize)
        {
            int vertexCount = data.ReadInt32(entry);
            int vertexOffset = data.ReadInt32(entry + 4);
            int indexCount = data.ReadInt32(entry + 8);
            int indexOffset = data.ReadInt32(entry + 12);
            int stripCount = data.ReadInt32(entry + 16);
            int stripOffset = data.ReadInt32(entry + 20);
            CheckCount(vertexCount, 2000000, "VTX vertex");
            CheckCount(indexCount, 6000000, "VTX index");
            CheckCount(stripCount, 16384, "VTX strip");

            SourceStripGroup group = new SourceStripGroup();
            int vertexData = entry + vertexOffset;
            for (int i = 0; i < vertexCount; i++)
            {
                int vertexEntry = CheckedOffset(data, vertexData, i, 9, "VTX vertex");
                group.Vertices.Add(new SourceVtxVertex(data.ReadUInt16(vertexEntry + 4)));
            }
            int indexData = entry + indexOffset;
            List<int> rawIndices = new List<int>(indexCount);
            for (int i = 0; i < indexCount; i++)
                rawIndices.Add(data.ReadUInt16(CheckedOffset(data, indexData, i, 2, "VTX index")));

            if (stripCount == 0)
            {
                if (rawIndices.Count % 3 != 0)
                    throw new InvalidDataException("A VTX strip group has indices that are not covered by triangle strips.");
                group.Indices.AddRange(rawIndices);
                return group;
            }

            if (stripOffset == 0)
                throw new InvalidDataException("A VTX strip group has strips but no strip table offset.");
            int stripData = entry + stripOffset;
            for (int stripIndex = 0; stripIndex < stripCount; stripIndex++)
            {
                int stripEntry = CheckedOffset(data, stripData, stripIndex, stripHeaderSize, "VTX strip");
                int stripIndexCount = data.ReadInt32(stripEntry);
                int stripIndexStart = data.ReadInt32(stripEntry + 4);
                byte stripFlags = data.ReadByte(stripEntry + 18);
                if (stripIndexCount < 0 || stripIndexStart < 0 || stripIndexStart > rawIndices.Count - stripIndexCount)
                    throw new InvalidDataException("A VTX strip points outside its strip group index buffer.");
                if (stripIndexCount == 0)
                    continue;

                if (VtxStripIsTriangleList(stripFlags, stripIndexCount))
                {
                    if (stripIndexCount % 3 != 0)
                        throw new InvalidDataException("A VTX triangle-list strip has an index count that is not divisible by three.");
                    for (int i = 0; i < stripIndexCount; i++)
                    {
                        if (rawIndices[stripIndexStart + i] >= vertexCount)
                            throw new InvalidDataException("A VTX strip index points outside its strip group vertex range.");
                        group.Indices.Add(rawIndices[stripIndexStart + i]);
                    }
                }
                else
                {
                    for (int i = 0; i + 2 < stripIndexCount; i++)
                    {
                        int a = rawIndices[stripIndexStart + i + ((i & 1) == 0 ? 0 : 1)];
                        int b = rawIndices[stripIndexStart + i + ((i & 1) == 0 ? 1 : 0)];
                        int c = rawIndices[stripIndexStart + i + 2];
                        if (a >= vertexCount || b >= vertexCount || c >= vertexCount)
                            throw new InvalidDataException("A VTX strip index points outside its strip group vertex range.");
                        if (a == b || b == c || a == c)
                            continue;
                        group.Indices.Add(a);
                        group.Indices.Add(b);
                        group.Indices.Add(c);
                    }
                }
            }
            return group;
        }

        /// <summary>
        /// STRIP_IS_TRILIST = 1, STRIP_IS_TRISTRIP = 2. Some compilers write neither (or both); the engine
        /// draws strip-group indices as a triangle list regardless, so an unflagged strip whose index count
        /// is a multiple of three is a list, anything else is treated as a strip.
        /// </summary>
        private static bool VtxStripIsTriangleList(byte flags, int indexCount)
        {
            int kind = flags & 0x03;
            if (kind == 0x01) return true;
            if (kind == 0x02) return false;
            return indexCount % 3 == 0;
        }

        private static int CheckedOffset(LittleEndianData data, int start, int index, int stride, string label)
        {
            long offset = (long)start + (long)index * stride;
            if (start < 0 || index < 0 || offset < 0 || offset + stride > data.Length)
                throw new InvalidDataException("The " + label + " table points outside its file.");
            return (int)offset;
        }

        private static void CheckCount(int count, int max, string label)
        {
            if (count < 0 || count > max)
                throw new InvalidDataException("The " + label + " count is invalid: " + count + ".");
        }
    }

    internal sealed class LittleEndianData
    {
        private readonly byte[] bytes;
        public int Length { get { return bytes.Length; } }

        public LittleEndianData(byte[] bytes)
        {
            this.bytes = bytes ?? throw new ArgumentNullException(nameof(bytes));
        }

        public byte ReadByte(int offset)
        {
            Ensure(offset, 1);
            return bytes[offset];
        }

        public ushort ReadUInt16(int offset)
        {
            Ensure(offset, 2);
            return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
        }

        public short ReadInt16(int offset)
        {
            return unchecked((short)ReadUInt16(offset));
        }

        public float ReadHalf(int offset)
        {
            ushort bits = ReadUInt16(offset);
            bool negative = (bits & 0x8000) != 0;
            int exponent = (bits >> 10) & 0x1f;
            int mantissa = bits & 0x03ff;
            float value;
            if (exponent == 0)
            {
                value = mantissa == 0 ? 0f : (float)(mantissa / 1024.0 * Math.Pow(2.0, -14.0));
            }
            else if (exponent == 0x1f)
            {
                value = mantissa == 0 ? float.PositiveInfinity : float.NaN;
            }
            else
            {
                value = (float)((1.0 + mantissa / 1024.0) * Math.Pow(2.0, exponent - 15));
            }
            return negative ? -value : value;
        }

        public uint ReadUInt32(int offset)
        {
            Ensure(offset, 4);
            return (uint)(bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24));
        }

        public ulong ReadUInt64(int offset)
        {
            return ReadUInt32(offset) | ((ulong)ReadUInt32(offset + 4) << 32);
        }

        public int ReadInt32(int offset)
        {
            return unchecked((int)ReadUInt32(offset));
        }

        public float ReadSingle(int offset)
        {
            Ensure(offset, 4);
            return BitConverter.ToSingle(bytes, offset);
        }

        public Vector3 ReadVector3(int offset)
        {
            return new Vector3(ReadSingle(offset), ReadSingle(offset + 4), ReadSingle(offset + 8));
        }

        public Vector4 ReadVector4(int offset)
        {
            return new Vector4(ReadSingle(offset), ReadSingle(offset + 4), ReadSingle(offset + 8), ReadSingle(offset + 12));
        }

        public string ReadFixedString(int offset, int length)
        {
            Ensure(offset, length);
            int count = 0;
            while (count < length && bytes[offset + count] != 0)
                count++;
            return System.Text.Encoding.ASCII.GetString(bytes, offset, count);
        }

        public string ReadCString(int offset)
        {
            if (offset < 0 || offset >= bytes.Length)
                throw new InvalidDataException("A string pointer points outside its file.");
            return ReadCStringOrEmpty(offset);
        }

        public string ReadCStringOrEmpty(int offset)
        {
            // Source MDL string indices are relative pointers. Some exported/older
            // models contain optional string fields with invalid offsets. Names are
            // non-essential to geometry import, so keep importing instead of aborting.
            if (offset < 0 || offset >= bytes.Length)
                return string.Empty;

            int end = offset;
            int limit = Math.Min(bytes.Length, offset + 4096);
            while (end < limit && bytes[end] != 0)
                end++;

            return System.Text.Encoding.ASCII.GetString(bytes, offset, end - offset);
        }

        private void Ensure(int offset, int count)
        {
            if (offset < 0 || count < 0 || (long)offset + count > bytes.Length)
                throw new InvalidDataException("A Source model field points outside its file.");
        }
    }

    internal sealed class SourceBodyPart
    {
        public readonly string Name;
        public readonly List<SourceMdlModel> Models = new List<SourceMdlModel>();
        public SourceBodyPart(string name) { Name = name; }
    }

    internal sealed class SourceAnimationDescriptor
    {
        public string Name;
        public float Fps;
        public int Flags;
        public int FrameCount;
        public int AnimationBlock;
        public int AnimationIndex;
        public int SectionIndex;
        public int SectionFrames;
        public int EntryOffset;
        public readonly List<SourceAnimationSection> Sections = new List<SourceAnimationSection>();
    }

    internal struct SourceAnimationSection
    {
        public int AnimationBlock;
        public int AnimationIndex;
        public SourceAnimationSection(int animationBlock, int animationIndex)
        {
            AnimationBlock = animationBlock;
            AnimationIndex = animationIndex;
        }
    }

    internal struct SourceAnimationBlock
    {
        public int DataStart;
        public int DataEnd;
        public SourceAnimationBlock(int dataStart, int dataEnd)
        {
            DataStart = dataStart;
            DataEnd = dataEnd;
        }
    }

    internal sealed class SourceSequence
    {
        public string Name;
        public int Flags;
        public bool HasAutoLayers;
        public readonly List<int> AnimationIndices = new List<int>();
        public readonly List<float> BoneWeights = new List<float>();
    }

    internal sealed class SourceMdlModel
    {
        public string Name;
        public int VertexCount;
        public int VertexOffset;
        /// <summary>Index of this model's first eyeball in the model-wide eye list.</summary>
        public int EyeStart;
        public readonly List<SourceMdlMesh> Meshes = new List<SourceMdlMesh>();
    }

    internal struct SourceMdlMesh
    {
        public int MaterialIndex;
        public int VertexIndexStart;
        public List<SourceMdlFlex> Flexes;
        /// <summary>mstudiomesh_t.materialtype: 1 = eyeball mesh; MaterialParam is then the model's eyeball index.</summary>
        public int MaterialType;
        public int MaterialParam;
        public SourceMdlMesh(int materialIndex, int vertexIndexStart, List<SourceMdlFlex> flexes)
        {
            MaterialType = 0;
            MaterialParam = 0;
            MaterialIndex = materialIndex;
            VertexIndexStart = vertexIndexStart;
            Flexes = flexes;
        }
    }

    internal sealed class SourceMdlFlex
    {
        public int DescriptorIndex;
        public int PairDescriptorIndex;
        public readonly List<SourceFlexVertexDelta> Vertices = new List<SourceFlexVertexDelta>();
        public SourceMdlFlex(int descriptorIndex, int pairDescriptorIndex)
        {
            DescriptorIndex = descriptorIndex;
            PairDescriptorIndex = pairDescriptorIndex;
        }
    }

    internal struct SourceFlexVertexDelta
    {
        public int VertexIndex;
        public Vector3 Position;
        public Vector3 Normal;
        public byte Side;
        public SourceFlexVertexDelta(int vertexIndex, Vector3 position, Vector3 normal, byte side)
        {
            VertexIndex = vertexIndex;
            Position = position;
            Normal = normal;
            Side = side;
        }
    }

    internal struct SourceBone
    {
        public string Name;
        public int ParentIndex;
        public Vector3 Position;
        public Vector4 Quaternion;
        public Vector3 Rotation;
        public Vector3 PositionScale;
        public Vector3 RotationScale;
        public Matrix4x4 PoseToBone;
        public bool HasPoseToBone;
        public SourceBone(string name, int parentIndex, Vector3 position, Vector4 quaternion,
            Vector3 rotation, Vector3 positionScale, Vector3 rotationScale)
        {
            Name = name;
            ParentIndex = parentIndex;
            Position = position;
            Quaternion = quaternion;
            Rotation = rotation;
            PositionScale = positionScale;
            RotationScale = rotationScale;
            PoseToBone = Matrix4x4.identity;
            HasPoseToBone = false;
        }
    }

    internal struct SourceVertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 Uv;
        public Vector3 BoneWeights;
        public Vector3 BoneIds;
        public SourceVertex(Vector3 position, Vector3 normal, Vector2 uv, Vector3 boneWeights, Vector3 boneIds)
        {
            Position = position;
            Normal = normal;
            Uv = uv;
            BoneWeights = boneWeights;
            BoneIds = boneIds;
        }
    }

    internal sealed class SourceVtxBodyPart
    {
        public readonly List<SourceVtxModel> Models = new List<SourceVtxModel>();
    }

    internal sealed class SourceVtxModel
    {
        public readonly List<List<SourceVtxMesh>> LodMeshes = new List<List<SourceVtxMesh>>();

        public List<SourceVtxMesh> Lod0Meshes
        {
            get { return LodMeshes.Count > 0 ? LodMeshes[0] : new List<SourceVtxMesh>(); }
        }
    }

    internal sealed class SourceVtxMesh
    {
        public readonly List<SourceStripGroup> StripGroups = new List<SourceStripGroup>();
    }

    internal sealed class SourceStripGroup
    {
        public readonly List<SourceVtxVertex> Vertices = new List<SourceVtxVertex>();
        public readonly List<int> Indices = new List<int>();
    }

    internal struct SourceVtxVertex
    {
        public int OriginalMeshVertexIndex;
        public SourceVtxVertex(int originalMeshVertexIndex) { OriginalMeshVertexIndex = originalMeshVertexIndex; }
    }
}
