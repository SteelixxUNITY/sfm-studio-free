// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Animation bridge for the ORIGINAL SourceFlexControls component.
    /// It does not replace or duplicate SourceFlexControls. Instead it copies the
    /// animation-friendly child channel values into the original Source UI controls
    /// and then asks SourceFlexControls to evaluate its normal Source flex graph.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(10001)]
    public sealed class SourceFlexAnimationBridge : MonoBehaviour
    {
        [SerializeField] private SourceFlexControls sourceControls;
        [SerializeField] private bool liveUpdate = true;
        [SerializeField] private SourceFlexAnimationChannel[] channels = new SourceFlexAnimationChannel[0];

        private FieldInfo uiControlsField;
        private FieldInfo leftValueField;
        private FieldInfo rightValueField;
        private FieldInfo nWayValueField;
        private MethodInfo applyMethod;
        private bool reflectionReady;

        public SourceFlexControls SourceControls { get { return sourceControls; } set { sourceControls = value; reflectionReady = false; } }
        public bool LiveUpdate { get { return liveUpdate; } set { liveUpdate = value; } }
        public SourceFlexAnimationChannel[] Channels { get { return channels; } }

        private void OnEnable()
        {
            ResolveSourceControls();
            ApplyChannels();
        }

        private void OnValidate()
        {
            ResolveSourceControls();
            ApplyChannels();
        }

        private void OnDidApplyAnimationProperties()
        {
            if (liveUpdate)
                ApplyChannels();
        }

        private void LateUpdate()
        {
            if (liveUpdate)
                ApplyChannels();
        }

        public void ApplyNow()
        {
            ApplyChannels();
        }

        public void SetChannels(SourceFlexAnimationChannel[] values)
        {
            channels = values ?? new SourceFlexAnimationChannel[0];
            ApplyChannels();
        }

        public void ApplyChannels()
        {
            ResolveSourceControls();
            if (sourceControls == null || channels == null || channels.Length == 0)
                return;
            if (!reflectionReady)
                return;

            try
            {
                Array uiArray = uiControlsField.GetValue(sourceControls) as Array;
                if (uiArray == null)
                    return;

                for (int i = 0; i < channels.Length; i++)
                {
                    SourceFlexAnimationChannel channel = channels[i];
                    if (channel == null)
                        continue;

                    int index = channel.SourceControlIndex;
                    if (index < 0 || index >= uiArray.Length)
                        continue;

                    object ui = uiArray.GetValue(index);
                    if (ui == null)
                        continue;

                    SetFloatField(leftValueField, ui, channel.LeftValue);
                    SetFloatField(rightValueField, ui, channel.RightValue);
                    SetFloatField(nWayValueField, ui, channel.NWayValue);
                }

                InvokeApplyMethod();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Source Flex animation bridge could not apply channel values: " + exception.Message);
            }
        }

        private static void SetFloatField(FieldInfo field, object target, float value)
        {
            if (field == null || target == null)
                return;
            if (field.FieldType == typeof(float))
                field.SetValue(target, Mathf.Clamp01(value));
        }

        private void ResolveSourceControls()
        {
            if (sourceControls == null)
                sourceControls = GetComponent<SourceFlexControls>();
            if (sourceControls == null)
                return;
            if (reflectionReady)
                return;

            Type type = sourceControls.GetType();
            uiControlsField = type.GetField("uiControls", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            applyMethod = type.GetMethod("ApplyNow", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (applyMethod == null)
                applyMethod = type.GetMethod("ApplyFlexWeights", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (uiControlsField == null)
                return;

            Type arrayType = uiControlsField.FieldType;
            Type elementType = arrayType.IsArray ? arrayType.GetElementType() : null;
            if (elementType == null)
                return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            leftValueField = elementType.GetField("leftValue", flags);
            rightValueField = elementType.GetField("rightValue", flags);
            nWayValueField = elementType.GetField("nWayValue", flags);

            reflectionReady = leftValueField != null && rightValueField != null && nWayValueField != null;
        }

        private void InvokeApplyMethod()
        {
            if (applyMethod == null)
                return;
            applyMethod.Invoke(sourceControls, null);
        }
    }
}
