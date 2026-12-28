"""Import the existing engine as a module to release startup compiler memory.

No precompiled cache is shipped or created by the isolated Python runtime.
Loading the source as a module avoids retaining direct-script parsing
allocations throughout the manager and worker lifetimes. A malformed local
cache or loader failure falls back to executing the original source once.
The main function is called outside the recovery boundary: no HID
operation or user command is ever retried by this entry point.
"""
from __future__ import annotations

import importlib.util
from pathlib import Path
import sys


def main():
    source = Path(__file__).with_name("server.py")
    spec = importlib.util.spec_from_file_location("server", source)
    if spec is None or spec.loader is None:
        raise ImportError("Cannot locate local engine source")
    module = importlib.util.module_from_spec(spec)
    sys.modules["server"] = module
    try:
        spec.loader.exec_module(module)
    except (ImportError, EOFError, ValueError, TypeError, OSError):
        sys.modules.pop("server", None)
        import runpy
        runpy.run_path(str(source), run_name="__main__")
        return
    module.main()


if __name__ == "__main__":
    main()