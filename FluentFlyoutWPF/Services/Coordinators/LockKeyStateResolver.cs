using System;

namespace FluentFlyoutWPF.Services.Coordinators;

#region Lock Key State Resolver

public static class LockKeyStateResolver
{
    #region Virtual Key Constants

    public const int CapsLockVirtualKey = 0x14;
    public const int NumLockVirtualKey = 0x90;
    public const int ScrollLockVirtualKey = 0x91;
    public const int InsertVirtualKey = 0x2D;

    #endregion

    #region State Resolution Logic

    public static LockKeyFlyoutRequest? Resolve(
        int vkCode,
        bool insertEnabled,
        Func<bool> isCapsLockOn,
        Func<bool> isNumLockOn,
        Func<bool> isScrollLockOn)
    {
        return vkCode switch
        {
            CapsLockVirtualKey => new LockKeyFlyoutRequest(
                "LockWindow_CapsLock",
                "Caps Lock",
                isCapsLockOn()),

            NumLockVirtualKey => new LockKeyFlyoutRequest(
                "LockWindow_NumLock",
                "Num Lock",
                isNumLockOn()),

            ScrollLockVirtualKey => new LockKeyFlyoutRequest(
                "LockWindow_ScrollLock",
                "Scroll Lock",
                isScrollLockOn()),

            InsertVirtualKey when insertEnabled => new LockKeyFlyoutRequest(
                "LockWindow_InsertPressed",
                "Insert pressed",
                IsOn: true,
                UsePressedText: true),

            _ => null
        };
    }

    #endregion
}

#endregion
