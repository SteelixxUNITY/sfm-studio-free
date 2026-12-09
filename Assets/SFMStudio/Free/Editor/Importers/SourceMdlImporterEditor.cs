// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEditor;
#if UNITY_2020_2_OR_NEWER
using UnityEditor.AssetImporters;
#else
using UnityEditor.Experimental.AssetImporters;
#endif
using UnityEngine;

namespace MdlUnityImporter
{
    [CustomEditor(typeof(SourceMdlScriptedImporter))]
    internal sealed class SourceMdlImporterEditor : ScriptedImporterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Source 1 MDL importer for Unity 2022.3. Supports MDL versions 44-49 with matching VVD v4 and VTX v7 files. Imports skinning, VTX LODs, bodygroups, materials, Source eyes, flexes and animation sequences. Unity 2019.4/2020.1 uses the legacy Experimental.AssetImporters namespace automatically.",
                MessageType.Info);

            EditorGUILayout.LabelField("Model Scale", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sourceUnitScale"),
                new GUIContent("Source Unit Scale"));

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Geometry", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importAllLods"),
                new GUIContent("Import All VTX LODs"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("optimizeMeshes"),
                new GUIContent("Optimize Meshes"));

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Eyes", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importSourceEyes"),
                new GUIContent("Import Source Eyes"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("eyesLookAtCamera"),
                new GUIContent("Eyes Look At Camera"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importLegacyEyeControls"),
                new GUIContent("Old Eye Controls", "Adds the previous Eye Controls / Eyes / Eye Material Controls objects and their rig scripts. Leave off when you use the SFM Eye Rig."));
            EditorGUILayout.HelpBox("Eyes are driven by the SFM Eye Rig: put the character in the scene and use Tools > SFM > SFM Studio > EYES > Set Up SFM Eyes. Turn on Old Eye Controls only for scenes that still animate the previous eye objects.", MessageType.None);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Source Features", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importBodygroupVariants"),
                new GUIContent("Import Bodygroup Variants"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importFlexes"),
                new GUIContent("Import Flexes / Facial Shapes"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("importAnimations"),
                new GUIContent("Import Animations"));

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("VRChat / Humanoid", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("createHumanoid"),
                new GUIContent("Humanoid Rig (VRChat)", "Adds an Animator with a Humanoid avatar (ValveBiped and common skeletons). The model is turned to face +Z, as Unity Humanoid requires."));
            using (new EditorGUI.DisabledScope(!serializedObject.FindProperty("createHumanoid").boolValue))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("humanoidTPose"),
                    new GUIContent("Calibrate As T-Pose", "Describes arms straight out / legs straight down to Unity so VRChat IK and animations line up. The mesh itself is not changed."));

            EditorGUILayout.Space(4f);
            EditorGUILayout.HelpBox(
                "Required sidecar files must be beside the .mdl: matching .vvd and one supported .vtx file. The screenshot's Missing Prefab GUID errors are from SourceBSPMaps/scene assets and cannot be repaired by the MDL importer alone.",
                MessageType.Warning);

            serializedObject.ApplyModifiedProperties();
            ApplyRevertGUI();
        }
    }
}
