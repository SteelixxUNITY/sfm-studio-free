// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Compatibility bridge for the MDL editor importer. The importer has historically
    /// produced SourceFlexControllerValue/SourceFlexUiControl/SourceFlexRule/SourceFlexOperation
    /// records, while the animation-ready runtime controller stores equivalent data in its
    /// *Data records. This extension keeps the importer API stable without introducing a second
    /// SourceFlexControls component.
    /// </summary>
    internal static class SourceFlexControlsCompatibility
    {
        public static void Configure(
            this SourceFlexControls controls,
            SkinnedMeshRenderer[] renderers,
            string[] descriptorNames,
            SourceFlexControllerValue[] sourceControllers,
            SourceFlexUiControl[] sourceUiControls,
            SourceFlexRule[] sourceRules,
            SourceFlexOperation[] sourceOperations)
        {
            if (controls == null)
                return;

            SourceFlexControllerData[] controllerData = new SourceFlexControllerData[
                sourceControllers == null ? 0 : sourceControllers.Length];
            for (int i = 0; i < controllerData.Length; i++)
            {
                SourceFlexControllerValue src = sourceControllers[i];
                if (src == null)
                    continue;
                controllerData[i] = new SourceFlexControllerData
                {
                    name = src.name,
                    type = src.type,
                    minimum = src.minimum,
                    maximum = src.maximum,
                    value = src.value
                };
            }

            SourceFlexUiData[] uiData = new SourceFlexUiData[
                sourceUiControls == null ? 0 : sourceUiControls.Length];
            for (int i = 0; i < uiData.Length; i++)
            {
                SourceFlexUiControl src = sourceUiControls[i];
                if (src == null)
                    continue;
                uiData[i] = new SourceFlexUiData
                {
                    name = src.name,
                    category = src.category,
                    leftController = src.leftController,
                    rightController = src.rightController,
                    nWayValueController = src.nWayValueController,
                    remapType = (byte)Mathf.Clamp(src.remapType, 0, 255),
                    channel = null
                };
            }

            SourceFlexRuleData[] ruleData = new SourceFlexRuleData[
                sourceRules == null ? 0 : sourceRules.Length];
            for (int i = 0; i < ruleData.Length; i++)
            {
                SourceFlexRule src = sourceRules[i];
                if (src == null)
                    continue;
                ruleData[i] = new SourceFlexRuleData
                {
                    descriptorIndex = src.descriptorIndex,
                    operationStart = src.operationStart,
                    operationCount = src.operationCount
                };
            }

            SourceFlexOperationData[] operationData = new SourceFlexOperationData[
                sourceOperations == null ? 0 : sourceOperations.Length];
            for (int i = 0; i < operationData.Length; i++)
            {
                SourceFlexOperation src = sourceOperations[i];
                operationData[i] = new SourceFlexOperationData
                {
                    opcode = src.opcode,
                    index = src.index,
                    operand = src.operand
                };
            }

            controls.ConfigureFromSourceData(
                renderers,
                descriptorNames,
                controllerData,
                uiData,
                ruleData,
                operationData);
        }
    }
}
