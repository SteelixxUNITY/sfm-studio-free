// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;

namespace MdlUnityImporter
{
    // Shared between the Editor MDL importer assembly and runtime flex scripts.
    // These must be PUBLIC because SourceMdlImporter.cs is compiled in the Editor
    // assembly while these data records live outside the Editor folder.

    [Serializable]
    public sealed class SourceFlexControllerValue
    {
        public string name;
        public string type;
        public float minimum;
        public float maximum;
        public float value;
    }

    [Serializable]
    public sealed class SourceFlexUiControl
    {
        public string name;
        public string category;

        public int leftController = -1;
        public int rightController = -1;
        public int nWayValueController = -1;
        public int remapType;

        public float leftValue;
        public float rightValue;
        public float nWayValue;
    }

    [Serializable]
    public sealed class SourceFlexRule
    {
        public int descriptorIndex = -1;
        public int operationStart;
        public int operationCount;
    }

    [Serializable]
    public struct SourceFlexOperation
    {
        public int opcode;
        public int index;
        public float operand;

        public SourceFlexOperation(int opcode, int index, float operand)
        {
            this.opcode = opcode;
            this.index = index;
            this.operand = operand;
        }
    }
}
