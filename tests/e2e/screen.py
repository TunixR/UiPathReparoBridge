"""Where things are on the Windows screen, in the physical pixels of the monitor Reparo sees."""

import ctypes
from ctypes import wintypes
from functools import cache

PER_MONITOR_AWARE_V2 = -4
MONITOR_DEFAULT_TO_PRIMARY = 1


class MonitorInfo(ctypes.Structure):
    _fields_ = [
        ("size", wintypes.DWORD),
        ("monitor", wintypes.RECT),
        ("work", wintypes.RECT),
        ("flags", wintypes.DWORD),
    ]


@cache
def _user32() -> ctypes.WinDLL:
    # Bound on first use: the module is imported on every system, and only the end-to-end suite calls it.
    user32 = ctypes.WinDLL("user32", use_last_error=True)
    user32.SetThreadDpiAwarenessContext.restype = ctypes.c_void_p
    user32.SetThreadDpiAwarenessContext.argtypes = [ctypes.c_void_p]
    user32.FindWindowW.restype = wintypes.HWND
    user32.FindWindowW.argtypes = [wintypes.LPCWSTR, wintypes.LPCWSTR]
    user32.FindWindowExW.restype = wintypes.HWND
    user32.FindWindowExW.argtypes = [
        wintypes.HWND,
        wintypes.HWND,
        wintypes.LPCWSTR,
        wintypes.LPCWSTR,
    ]
    user32.GetWindowRect.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.RECT)]
    user32.GetWindowThreadProcessId.argtypes = [
        wintypes.HWND,
        ctypes.POINTER(wintypes.DWORD),
    ]
    user32.GetForegroundWindow.restype = wintypes.HWND
    user32.MonitorFromWindow.restype = wintypes.HMONITOR
    user32.MonitorFromWindow.argtypes = [wintypes.HWND, wintypes.DWORD]
    user32.GetMonitorInfoW.argtypes = [wintypes.HMONITOR, ctypes.POINTER(MonitorInfo)]
    return user32


def monitor_size() -> tuple[int, int]:
    """The monitor the Bridge's screenshot shows: the one with the foreground window."""
    monitor = _monitor()
    return monitor.right - monitor.left, monitor.bottom - monitor.top


def centre_of(window_title: str, text: str) -> tuple[int, int]:
    """The centre of the control showing `text`, anywhere in the window, in the screenshot's pixels."""
    user32 = _user32()
    _ = user32.SetThreadDpiAwarenessContext(PER_MONITOR_AWARE_V2)
    control = _find_child(_window(window_title), text)
    assert control, f"no control {text!r} in {window_title!r}"
    area = wintypes.RECT()
    assert user32.GetWindowRect(control, ctypes.byref(area))
    monitor = _monitor()
    return (
        (area.left + area.right) // 2 - monitor.left,
        (area.top + area.bottom) // 2 - monitor.top,
    )


def process_of(window_title: str) -> int:
    user32 = _user32()
    process = wintypes.DWORD()
    assert user32.GetWindowThreadProcessId(_window(window_title), ctypes.byref(process))
    return process.value


def _window(title: str) -> int:
    window = _user32().FindWindowW(None, title)
    assert window, f"no window {title!r}"
    return window


def _find_child(parent: int, text: str) -> int | None:
    user32 = _user32()
    if found := user32.FindWindowExW(parent, None, None, text):
        return found
    child = user32.FindWindowExW(parent, None, None, None)
    while child:
        if found := _find_child(child, text):
            return found
        child = user32.FindWindowExW(parent, child, None, None)
    return None


def _monitor() -> wintypes.RECT:
    user32 = _user32()
    _ = user32.SetThreadDpiAwarenessContext(PER_MONITOR_AWARE_V2)
    monitor = user32.MonitorFromWindow(
        user32.GetForegroundWindow(), MONITOR_DEFAULT_TO_PRIMARY
    )
    info = MonitorInfo(size=ctypes.sizeof(MonitorInfo))
    assert user32.GetMonitorInfoW(monitor, ctypes.byref(info))
    return info.monitor
