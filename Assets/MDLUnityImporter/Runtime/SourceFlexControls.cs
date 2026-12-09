// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceFlexControllerData
    {
        public string name;
        public string type;
        public float minimum;
        public float maximum;
        public float value;
    }

    [Serializable]
    public sealed class SourceFlexUiData
    {
        public string name;
        public string category;
        public int leftController = -1;
        public int rightController = -1;
        public int nWayValueController = -1;
        public byte remapType;
        public SourceFlexControlChannel channel;
    }

    [Serializable]
    public sealed class SourceFlexRuleData
    {
        public int descriptorIndex = -1;
        public int operationStart;
        public int operationCount;
    }

    [Serializable]
    public sealed class SourceFlexOperationData
    {
        public int opcode;
        public int index;
        public float operand;
    }

    [Serializable]
    public sealed class SourceFlexTargetData
    {
        public string name;
        public SourceFlexAnimationBlendshapeLink[] links = new SourceFlexAnimationBlendshapeLink[0];
    }

    [Serializable]
    public sealed class SourceFlexAnimationBlendshapeLink
    {
        public SkinnedMeshRenderer renderer;
        public int blendShapeIndex = -1;
    }

    /// <summary>
    /// Animation-ready Source 1 flex controller. Unlike the old inspector-only controller,
    /// the actual control values live on SourceFlexControlChannel child objects, which makes them
    /// ordinary serialized float properties that Unity's Animation window can key.
    /// The original Source rule graph is retained and evaluated so the animated UI controls feed
    /// the imported morph targets rather than bypassing the Source flex system.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(10000)]
    public sealed class SourceFlexControls : MonoBehaviour
    {
        private const int OPCODE_CONST = 1;
        private const int OPCODE_FETCH1 = 2;
        private const int OPCODE_FETCH2 = 3;
        private const int OPCODE_ADD = 4;
        private const int OPCODE_SUB = 5;
        private const int OPCODE_MUL = 6;
        private const int OPCODE_DIV = 7;
        private const int OPCODE_NEG = 8;
        private const int OPCODE_EXP = 9;
        private const int OPCODE_OPEN = 10;
        private const int OPCODE_CLOSE = 11;
        private const int OPCODE_COMMA = 12;
        private const int OPCODE_MAX = 13;
        private const int OPCODE_MIN = 14;
        private const int OPCODE_TWOWAY0 = 15;
        private const int OPCODE_TWOWAY1 = 16;
        private const int OPCODE_NWAY = 17;
        private const int OPCODE_COMBO = 18;
        private const int OPCODE_DOMINATE = 19;
        private const int OPCODE_DME_LOWER = 20;
        private const int OPCODE_DME_UPPER = 21;
        private const int OPCODE_SQRT = 22;
        private const int OPCODE_REMAPVALCLAMPED = 23;
        private const int OPCODE_SIN = 24;
        private const int OPCODE_COS = 25;
        private const int OPCODE_ABS = 26;

        [SerializeField] private bool enabledControls = true;
        [SerializeField] private bool liveUpdate = true;
        [SerializeField] private float weightMultiplier = 1f;
        [SerializeField] private Transform animationControlsRoot;
        [SerializeField] private SourceFlexControllerData[] controllers = new SourceFlexControllerData[0];
        [SerializeField] private SourceFlexUiData[] uiControls = new SourceFlexUiData[0];
        [SerializeField] private SourceFlexRuleData[] rules = new SourceFlexRuleData[0];
        [SerializeField] private SourceFlexOperationData[] operations = new SourceFlexOperationData[0];
        [SerializeField] private SourceFlexTargetData[] targets = new SourceFlexTargetData[0];

        [NonSerialized] private float[] controllerValues = new float[0];
        [NonSerialized] private float[] descriptorValues = new float[0];
        [NonSerialized] private int[] descriptorRuleIndex = new int[0];
        [NonSerialized] private byte[] descriptorState = new byte[0];
        [NonSerialized] private bool initialized;

        public bool EnabledControls { get { return enabledControls; } set { enabledControls = value; } }
        public bool LiveUpdate { get { return liveUpdate; } set { liveUpdate = value; } }
        public float WeightMultiplier { get { return weightMultiplier; } set { weightMultiplier = value; } }
        public SourceFlexUiData[] UiControls { get { return uiControls; } }
        public SourceFlexTargetData[] Targets { get { return targets; } }
        public SourceFlexControllerData[] Controllers { get { return controllers; } }

        private void OnEnable()
        {
            initialized = false;
            EnsureRuntimeState();
            ApplyAll(true);
        }

        private void OnValidate()
        {
            Sanitize();
            initialized = false;
            EnsureRuntimeState();
            ApplyAll(true);
        }

        private void OnDidApplyAnimationProperties()
        {
            if (liveUpdate)
                ApplyAll(true);
        }

        private void LateUpdate()
        {
            if (liveUpdate)
                ApplyAll(false);
        }

        public void ApplyNow()
        {
            ApplyAll(true);
        }

        /// <summary>
        /// Called by the MDL importer. The importer passes simple serializable data instead of
        /// editor-only MDL parser classes, so this component remains usable by Unity Animation and
        /// in player builds.
        /// </summary>
        public void ConfigureFromSourceData(
            SkinnedMeshRenderer[] renderers,
            string[] descriptorNames,
            SourceFlexControllerData[] sourceControllers,
            SourceFlexUiData[] sourceUiControls,
            SourceFlexRuleData[] sourceRules,
            SourceFlexOperationData[] sourceOperations)
        {
            controllers = sourceControllers ?? new SourceFlexControllerData[0];
            uiControls = sourceUiControls ?? new SourceFlexUiData[0];
            rules = sourceRules ?? new SourceFlexRuleData[0];
            operations = sourceOperations ?? new SourceFlexOperationData[0];
            BuildTargets(renderers, descriptorNames);
            BuildAnimationChannels();
            Sanitize();
            initialized = false;
            EnsureRuntimeState();
            ApplyAll(true);
        }

        /// <summary>
        /// Rebuilds target links from the current model while preserving animated channel values.
        /// </summary>
        public void RebuildTargets()
        {
            SkinnedMeshRenderer[] renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            List<string> names = new List<string>();
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null && !string.IsNullOrEmpty(targets[i].name))
                    names.Add(targets[i].name);
            }
            BuildTargets(renderers, names.ToArray());
            BuildAnimationChannels();
            initialized = false;
            ApplyAll(true);
        }

        private void BuildTargets(SkinnedMeshRenderer[] renderers, string[] descriptorNames)
        {
            Dictionary<string, List<SourceFlexAnimationBlendshapeLink>> grouped =
                new Dictionary<string, List<SourceFlexAnimationBlendshapeLink>>(StringComparer.OrdinalIgnoreCase);

            if (renderers != null)
            {
                for (int r = 0; r < renderers.Length; r++)
                {
                    SkinnedMeshRenderer renderer = renderers[r];
                    if (renderer == null || renderer.sharedMesh == null)
                        continue;
                    Mesh mesh = renderer.sharedMesh;
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                    {
                        string shapeName = mesh.GetBlendShapeName(i);
                        if (string.IsNullOrEmpty(shapeName))
                            continue;
                        List<SourceFlexAnimationBlendshapeLink> list;
                        if (!grouped.TryGetValue(shapeName, out list))
                        {
                            list = new List<SourceFlexAnimationBlendshapeLink>();
                            grouped.Add(shapeName, list);
                        }
                        list.Add(new SourceFlexAnimationBlendshapeLink { renderer = renderer, blendShapeIndex = i });
                    }
                }
            }

            Dictionary<string, float> oldWeights = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < targets.Length; i++)
            {
                SourceFlexTargetData old = targets[i];
                if (old == null || old.links == null || string.IsNullOrEmpty(old.name))
                    continue;
                float sum = 0f;
                int count = 0;
                for (int j = 0; j < old.links.Length; j++)
                {
                    SourceFlexAnimationBlendshapeLink link = old.links[j];
                    if (link == null || link.renderer == null || link.renderer.sharedMesh == null ||
                        link.blendShapeIndex < 0 || link.blendShapeIndex >= link.renderer.sharedMesh.blendShapeCount)
                        continue;
                    sum += link.renderer.GetBlendShapeWeight(link.blendShapeIndex) / 100f;
                    count++;
                }
                if (count > 0)
                    oldWeights[old.name] = Mathf.Clamp01(sum / count);
            }

            List<SourceFlexTargetData> rebuilt = new List<SourceFlexTargetData>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (descriptorNames != null)
            {
                for (int i = 0; i < descriptorNames.Length; i++)
                {
                    string name = descriptorNames[i];
                    if (string.IsNullOrEmpty(name) || !seen.Add(name))
                        continue;
                    List<SourceFlexAnimationBlendshapeLink> links;
                    grouped.TryGetValue(name, out links);
                    rebuilt.Add(new SourceFlexTargetData
                    {
                        name = name,
                        links = links != null ? links.ToArray() : new SourceFlexAnimationBlendshapeLink[0]
                    });
                }
            }

            // Preserve any actual blendshapes not present in the descriptor list.
            foreach (KeyValuePair<string, List<SourceFlexAnimationBlendshapeLink>> pair in grouped)
            {
                if (!seen.Add(pair.Key))
                    continue;
                rebuilt.Add(new SourceFlexTargetData
                {
                    name = pair.Key,
                    links = pair.Value.ToArray()
                });
            }

            targets = rebuilt.ToArray();
        }

        private void BuildAnimationChannels()
        {
            if (uiControls == null)
                uiControls = new SourceFlexUiData[0];
            if (animationControlsRoot == null)
            {
                GameObject root = new GameObject("Source Flex Animation Controls");
                root.transform.SetParent(transform, false);
                animationControlsRoot = root.transform;
            }

            Dictionary<string, SourceFlexControlChannel> existing = new Dictionary<string, SourceFlexControlChannel>(StringComparer.OrdinalIgnoreCase);
            SourceFlexControlChannel[] oldChannels = animationControlsRoot.GetComponentsInChildren<SourceFlexControlChannel>(true);
            for (int i = 0; i < oldChannels.Length; i++)
            {
                if (oldChannels[i] == null)
                    continue;
                existing[oldChannels[i].gameObject.name] = oldChannels[i];
            }

            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < uiControls.Length; i++)
            {
                SourceFlexUiData ui = uiControls[i];
                if (ui == null)
                    continue;

                string baseName = string.IsNullOrWhiteSpace(ui.name) ? "Control_" + i : SanitizeName(ui.name);
                string objectName = baseName;
                int suffix = 2;
                while (!used.Add(objectName))
                    objectName = baseName + "_" + suffix++;

                SourceFlexControlChannel channel = null;
                if (!existing.TryGetValue(objectName, out channel) || channel == null)
                {
                    GameObject go = new GameObject(objectName);
                    go.transform.SetParent(animationControlsRoot, false);
                    channel = go.AddComponent<SourceFlexControlChannel>();
                }

                // Only initialize the channel on first creation. Existing animation values survive reimport.
                if (ui.channel == null)
                {
                    float left = GetUiDefault(ui.leftController);
                    float right = ui.rightController >= 0 ? GetUiDefault(ui.rightController) : 0f;
                    float nway = ui.nWayValueController >= 0 ? GetUiDefault(ui.nWayValueController) : 0f;
                    channel.Configure(left, right, nway);
                }
                ui.channel = channel;
            }
        }

        private float GetUiDefault(int index)
        {
            if (controllers == null || index < 0 || index >= controllers.Length || controllers[index] == null)
                return 0f;
            SourceFlexControllerData c = controllers[index];
            float span = c.maximum - c.minimum;
            return Mathf.Abs(span) > 0.000001f ? Mathf.Clamp01((0f - c.minimum) / span) : 0f;
        }

        private static string SanitizeName(string value)
        {
            char[] chars = value.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ')
                    continue;
                chars[i] = '_';
            }
            string result = new string(chars).Trim();
            return string.IsNullOrEmpty(result) ? "Control" : result;
        }

        private void EnsureRuntimeState()
        {
            int controllerCount = controllers != null ? controllers.Length : 0;
            int descriptorCount = targets != null ? targets.Length : 0;
            controllerValues = controllerCount == 0 ? new float[0] : new float[controllerCount];
            descriptorValues = descriptorCount == 0 ? new float[0] : new float[descriptorCount];
            descriptorRuleIndex = descriptorCount == 0 ? new int[0] : new int[descriptorCount];
            descriptorState = descriptorCount == 0 ? new byte[0] : new byte[descriptorCount];
            for (int i = 0; i < descriptorRuleIndex.Length; i++) descriptorRuleIndex[i] = -1;

            if (rules != null)
            {
                for (int i = 0; i < rules.Length; i++)
                {
                    SourceFlexRuleData rule = rules[i];
                    if (rule == null || rule.descriptorIndex < 0 || rule.descriptorIndex >= descriptorRuleIndex.Length)
                        continue;
                    descriptorRuleIndex[rule.descriptorIndex] = i;
                }
            }
        }

        private void Sanitize()
        {
            if (controllers == null) controllers = new SourceFlexControllerData[0];
            if (uiControls == null) uiControls = new SourceFlexUiData[0];
            if (rules == null) rules = new SourceFlexRuleData[0];
            if (operations == null) operations = new SourceFlexOperationData[0];
            if (targets == null) targets = new SourceFlexTargetData[0];
        }

        private void ApplyAll(bool force)
        {
            if (!enabledControls)
                return;
            Sanitize();
            EnsureControlChannels();
            EnsureRuntimeStateIfNeeded();
            ReadControllerValues();

            for (int i = 0; i < descriptorValues.Length; i++)
            {
                descriptorState[i] = 0;
                descriptorValues[i] = 0f;
            }

            for (int i = 0; i < descriptorValues.Length; i++)
                descriptorValues[i] = Mathf.Clamp01(EvaluateDescriptor(i, 0));

            for (int i = 0; i < targets.Length; i++)
            {
                SourceFlexTargetData target = targets[i];
                if (target == null || target.links == null)
                    continue;
                float weight = Mathf.Clamp01(descriptorValues[i] * weightMultiplier) * 100f;
                for (int j = 0; j < target.links.Length; j++)
                {
                    SourceFlexAnimationBlendshapeLink link = target.links[j];
                    if (link == null || link.renderer == null || link.renderer.sharedMesh == null)
                        continue;
                    if (link.blendShapeIndex < 0 || link.blendShapeIndex >= link.renderer.sharedMesh.blendShapeCount)
                        continue;
                    link.renderer.SetBlendShapeWeight(link.blendShapeIndex, weight);
                }
            }
            initialized = true;
        }

        private void EnsureRuntimeStateIfNeeded()
        {
            int controllerCount = controllers != null ? controllers.Length : 0;
            int targetCount = targets != null ? targets.Length : 0;
            if (controllerValues == null || controllerValues.Length != controllerCount ||
                descriptorValues == null || descriptorValues.Length != targetCount)
                EnsureRuntimeState();
        }

        private void EnsureControlChannels()
        {
            if (uiControls == null)
                return;
            for (int i = 0; i < uiControls.Length; i++)
            {
                if (uiControls[i] != null && uiControls[i].channel == null)
                    BuildAnimationChannels();
            }
        }

        private void ReadControllerValues()
        {
            for (int i = 0; i < controllerValues.Length; i++)
                controllerValues[i] = 0f;

            if (controllers != null)
            {
                for (int i = 0; i < controllers.Length; i++)
                {
                    SourceFlexControllerData c = controllers[i];
                    controllerValues[i] = c != null ? Mathf.Lerp(c.minimum, c.maximum, Mathf.Clamp01(c.value)) : 0f;
                }
            }

            if (uiControls == null)
                return;
            for (int i = 0; i < uiControls.Length; i++)
            {
                SourceFlexUiData ui = uiControls[i];
                if (ui == null || ui.channel == null)
                    continue;
                WriteControllerFromChannel(ui.leftController, ui.channel.LeftValue);
                if (ui.rightController >= 0)
                    WriteControllerFromChannel(ui.rightController, ui.channel.RightValue);
                if (ui.nWayValueController >= 0)
                    WriteControllerFromChannel(ui.nWayValueController, ui.channel.NWayValue);
            }
        }

        private void WriteControllerFromChannel(int index, float normalized)
        {
            if (index < 0 || index >= controllers.Length || index >= controllerValues.Length || controllers[index] == null)
                return;
            SourceFlexControllerData c = controllers[index];
            controllerValues[index] = Mathf.Lerp(c.minimum, c.maximum, Mathf.Clamp01(normalized));
        }

        private float EvaluateDescriptor(int descriptorIndex, int depth)
        {
            if (descriptorIndex < 0 || descriptorIndex >= descriptorValues.Length || depth > 64)
                return 0f;
            if (descriptorState[descriptorIndex] == 2)
                return descriptorValues[descriptorIndex];
            if (descriptorState[descriptorIndex] == 1)
                return 0f;

            descriptorState[descriptorIndex] = 1;
            int ruleIndex = descriptorRuleIndex[descriptorIndex];
            float result = 0f;
            if (ruleIndex >= 0 && ruleIndex < rules.Length)
            {
                SourceFlexRuleData rule = rules[ruleIndex];
                result = EvaluateRule(rule, depth + 1);
            }
            descriptorValues[descriptorIndex] = result;
            descriptorState[descriptorIndex] = 2;
            return result;
        }

        private float EvaluateRule(SourceFlexRuleData rule, int depth)
        {
            if (rule == null || operations == null || rule.operationCount <= 0 || depth > 64)
                return 0f;

            List<float> stack = new List<float>(32);
            int start = Mathf.Max(0, rule.operationStart);
            int end = Mathf.Min(operations.Length, start + Mathf.Max(0, rule.operationCount));
            for (int i = start; i < end; i++)
            {
                SourceFlexOperationData op = operations[i];
                if (op == null) continue;
                switch (op.opcode)
                {
                    case OPCODE_CONST: Push(stack, op.operand); break;
                    case OPCODE_FETCH1: Push(stack, op.index >= 0 && op.index < controllerValues.Length ? controllerValues[op.index] : 0f); break;
                    case OPCODE_FETCH2: Push(stack, EvaluateDescriptor(op.index, depth + 1)); break;
                    case OPCODE_ADD: Binary(stack, (a, b) => a + b); break;
                    case OPCODE_SUB: Binary(stack, (a, b) => a - b); break;
                    case OPCODE_MUL: Binary(stack, (a, b) => a * b); break;
                    case OPCODE_DIV: Binary(stack, (a, b) => Mathf.Abs(b) > 0.000001f ? a / b : 0f); break;
                    case OPCODE_NEG: Unary(stack, a => -a); break;
                    case OPCODE_EXP: Binary(stack, (a, b) => Mathf.Pow(Mathf.Abs(a), b)); break;
                    case OPCODE_OPEN:
                    case OPCODE_CLOSE:
                    case OPCODE_COMMA:
                        break;
                    case OPCODE_MAX: Binary(stack, Mathf.Max); break;
                    case OPCODE_MIN: Binary(stack, Mathf.Min); break;
                    case OPCODE_TWOWAY0: Unary(stack, a => a < 0.5f ? 1f - a * 2f : 0f); break;
                    case OPCODE_TWOWAY1: Unary(stack, a => a > 0.5f ? a * 2f - 1f : 0f); break;
                    case OPCODE_NWAY: Unary(stack, a => Mathf.Clamp01(a)); break;
                    case OPCODE_COMBO: Binary(stack, (a, b) => a * b); break;
                    case OPCODE_DOMINATE: Binary(stack, (a, b) => a * (1f - Mathf.Clamp01(b))); break;
                    case OPCODE_DME_LOWER:
                    case OPCODE_DME_UPPER:
                        // The DME eyelid operators use view/eyeball state that is not present in
                        // a static Unity flex graph. Preserve the incoming flex value rather than
                        // destroying the animation signal.
                        break;
                    case OPCODE_SQRT: Unary(stack, a => Mathf.Sqrt(Mathf.Max(0f, a))); break;
                    case OPCODE_REMAPVALCLAMPED: Unary(stack, a => Mathf.Clamp01(a)); break;
                    case OPCODE_SIN: Unary(stack, a => Mathf.Sin(a)); break;
                    case OPCODE_COS: Unary(stack, a => Mathf.Cos(a)); break;
                    case OPCODE_ABS: Unary(stack, Mathf.Abs); break;
                }
            }
            return stack.Count > 0 ? Mathf.Clamp01(stack[stack.Count - 1]) : 0f;
        }

        private static void Push(List<float> stack, float value)
        {
            if (stack.Count >= 256)
                return;
            stack.Add(float.IsNaN(value) || float.IsInfinity(value) ? 0f : value);
        }

        private delegate float BinaryOp(float a, float b);
        private delegate float UnaryOp(float a);

        private static void Binary(List<float> stack, BinaryOp operation)
        {
            if (stack.Count < 2) return;
            float b = stack[stack.Count - 1];
            float a = stack[stack.Count - 2];
            stack.RemoveAt(stack.Count - 1);
            stack[stack.Count - 1] = operation(a, b);
        }

        private static void Unary(List<float> stack, UnaryOp operation)
        {
            if (stack.Count == 0) return;
            int index = stack.Count - 1;
            stack[index] = operation(stack[index]);
        }
    }
}
