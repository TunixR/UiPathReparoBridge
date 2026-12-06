using System.Runtime.InteropServices;
using static Reparo.UiPathBridge.Core.Vision.NativeMethods;

namespace Reparo.UiPathBridge.Core.Vision;

internal static class Inputs
{
    public static NativeMethods.Input Mouse(uint flags, int x = 0, int y = 0, int data = 0) =>
        new() { Type = InputMouse, Union = { Mouse = new() { X = x, Y = y, Data = unchecked((uint)data), Flags = flags } } };

    public static NativeMethods.Input Keyboard(ushort virtualKey, ushort scanCode, uint flags) =>
        new() { Type = InputKeyboard, Union = { Keyboard = new() { VirtualKey = virtualKey, ScanCode = scanCode, Flags = flags } } };

    public static void Send(params NativeMethods.Input[] inputs)
    {
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.Input>());
        if (sent != inputs.Length)
        {
            throw new ActionRefusedException($"Windows took {sent} of {inputs.Length} input events (error {Marshal.GetLastWin32Error()})");
        }
    }
}
