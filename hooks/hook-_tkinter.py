import os
from PyInstaller.utils.hooks.tcl_tk import tcltk_info

KEEP_ENC = {"utf-8.enc", "ascii.enc", "cp936.enc", "iso8859-1.enc",
            "unicode.enc", "cp1252.enc", "iso8859-15.enc"}

def _keep(dest):
    d = os.path.normpath(dest)
    low = d.lower()
    parts = low.split(os.sep)
    if "tzdata" in parts or "msgs" in parts or "images" in parts:
        return False
    if "tcl8" in parts:
        return False
    if "encoding" in parts:
        return os.path.basename(low) in KEEP_ENC
    if os.path.basename(low).startswith("http-"):
        return False
    if "tcltest" in low:
        return False
    return True

def hook(hook_api):
    if tcltk_info.tcl_data_missing:
        raise SystemExit("Tcl data dir missing")
    if tcltk_info.tk_data_missing:
        raise SystemExit("Tk data dir missing")
    keep = [t for t in tcltk_info.data_files if _keep(t[0])]
    hook_api.add_datas(keep)
