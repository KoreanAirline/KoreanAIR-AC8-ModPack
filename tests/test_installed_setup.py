"""Exercise Setup from its installed path with an embedded offline fixture.

The fixture uses a dummy game, a private backup directory and isolated Engine.ini.
Only the test copy of Setup runs. No game, launcher, network or UI is required.
"""
import hashlib
import json
import os
from pathlib import Path
import stat
import struct
import subprocess
import tempfile
import zipfile


TESTS = Path(__file__).resolve().parent
SRC = TESTS.parent / "src"
CSC = Path("C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe")
PACK = "KoreanAIR_AC8_ModPack"
WIN = "Game/Binaries/Win64/"
MODS = WIN + "UE4SS/Mods/"
AIM = MODS + "AC8MouseAim/"
DRIVER = """
using System;
using System.IO;
using System.Reflection;
using KoreanAIR;
class Fixture {
 [STAThread] static int Main(string[] args) {
  string root=args[1];
  Core.FrameGenerationTestDirectory=Path.Combine(root,"test-settings");
  if(args[0]=="pause") { Core.Suspend(root,true);return 0; }
  if(args[0]=="resume") { Core.Suspend(root,false);return 0; }
  if(args[0]=="fg") { Core.SetFrameGeneration(root,true);return 0; }
  if(args[0]=="update") {
   var me=Assembly.GetExecutingAssembly();
   using(var zip=me.GetManifestResourceStream("Payload.zip"))
    Core.UpdatePreservingState(root,zip,me.Location);
   return 0;
  }
  return (int)typeof(Setup).GetMethod("Main",BindingFlags.NonPublic|BindingFlags.Static)
   .Invoke(null,new object[]{args});
 }
}
"""


def compile_setup(base, env):
    payload = base / "Payload.zip"
    driver = base / "Fixture.cs"
    driver.write_text(DRIVER, encoding="utf-8")
    files = []
    with zipfile.ZipFile(payload, "w") as archive:
        for path in ["launcher.exe", WIN + "dwmapi.dll", AIM + "Scripts/main.lua",
                     AIM + "config.ini", AIM + "display.ini", AIM + "subtitle.ini",
                     PACK + "/README_ENG.txt"]:
            data = b"fixture " + path.encode()
            archive.writestr(path, data)
            files.append(dict(path=path, source=path, group="runtime", mutable=path.endswith(".ini"),
                              hash=hashlib.sha256(data).hexdigest()))
        archive.writestr("manifest.json", json.dumps(dict(files=files, legacy={})))
    setup = base / "External.exe"
    refs = ["System.Windows.Forms", "System.Drawing", "System.Web.Extensions",
            "System.IO.Compression", "System.IO.Compression.FileSystem"]
    sources = ["PackCore", "CampaignSubtitles", "GameInputCompatibility", "Ui", "UpdateCore", "Setup"]
    subprocess.run([CSC, "/nologo", "/target:exe", "/platform:x64", "/main:Fixture",
                    "/define:FRAME_GENERATION_TEST", "/out:" + str(setup),
                    "/resource:" + str(payload) + ",Payload.zip",
                    *["/reference:" + name + ".dll" for name in refs],
                    *[SRC / (name + ".cs") for name in sources], driver],
                   cwd=base, env=env, check=True, creationflags=subprocess.CREATE_NO_WINDOW)
    return setup


def exercise(base):
    env = dict(os.environ, TEMP=str(base), TMP=str(base), LOCALAPPDATA=str(base))
    setup = compile_setup(base, env)
    root = base / "Mock AC8"
    installed = root / PACK / "Setup.exe"
    record = root / PACK / "installed.json"
    proxy = root / WIN / "dwmapi.dll"
    parked = root / PACK / "Disabled" / WIN / "dwmapi.dll"
    settings = root / "test-settings/Engine.ini"
    mods = root / MODS / "mods.txt"
    readme = root / PACK / "README_ENG.txt"

    def run(exe, command, *args, expected=0):
        result = subprocess.run([exe, command, root, *args], cwd=base, env=env,
                                creationflags=subprocess.CREATE_NO_WINDOW,
                                capture_output=True, timeout=20)
        if result.returncode != expected:
            log = base / "KoreanAIR_AC8_Setup_error.txt"
            reason = log.read_text(encoding="utf-8-sig")[:1000] if log.exists() else result.stderr
            raise AssertionError((exe.name, command, result.returncode, reason))

    def put(path, data):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    def state():
        return json.loads(record.read_text(encoding="utf-8-sig"))

    # Seed an empty record to keep all original-file backups inside the test.
    empty = dict(root=str(root), backup=str(base / "backup"), files=[])
    put(record, json.dumps(empty).encode())
    pe = bytearray(1024)
    for pos, fmt, value in [(0, "H", 0x5A4D), (60, "I", 128), (128, "I", 0x4550),
                            (132, "H", 0x8664), (152, "H", 0x20B), (208, "I", 0x1000)]:
        struct.pack_into("<" + fmt, pe, pos, value)
    put(root / WIN / "AceCombat8.exe", pe)
    put(root / "start_protected_game.exe", pe)
    put(root / "EasyAntiCheat/Settings.json", b'{"executable":"Game/Binaries/Win64/AceCombat8.exe"}')
    original = b"[Other]\r\nQuality=3\r\n"
    put(settings, original)
    put(mods, b"Other : 1\r\n")
    run(setup, "--install", "0", "1", "0")
    assert installed.read_bytes() == setup.read_bytes()
    user = {root / AIM / p: ("[custom]\r\nfile=" + p + "\r\n").encode("utf-16")
            for p in ("config.ini", "display.ini", "subtitle.ini")}
    for path, data in user.items():
        put(path, data)
    disabled = b"\xef\xbb\xbfOther : 1\n\n  ac8mouseaim : 0 ; manual\nLater : 0\n"
    put(mods, disabled)
    run(setup, "fg")
    run(setup, "update")
    assert mods.read_bytes() == disabled
    assert state()["mouse"] and not state()["display"]
    assert settings.read_bytes().startswith(original) and settings.read_bytes() != original
    run(setup, "pause")
    run(setup, "update")

    def assert_parked():
        assert state()["suspended"] and not state()["frameGeneration"]["live"]
        assert not proxy.exists() and parked.exists()
        assert settings.read_bytes() == original and mods.read_bytes() == disabled
        assert all(p.read_bytes() == data for p, data in user.items())

    assert_parked()
    before = readme.read_bytes()
    readme.write_bytes(b"changed")
    run(setup, "--uninstall", expected=1)  # Ownership check fails after resume.
    assert_parked()
    assert readme.read_bytes() == b"changed"
    readme.write_bytes(before)
    readme.chmod(stat.S_IREAD)
    try:
        run(setup, "--uninstall", expected=1)  # Force rollback after deletions.
        assert_parked()
        assert readme.read_bytes() == before
    finally:
        readme.chmod(stat.S_IWRITE)
    run(setup, "resume")
    run(installed, "--install", "0", "0", "1")
    assert state()["display"] and not state()["mouse"]
    assert all(p.read_bytes() == data for p, data in user.items())
    assert mods.read_text().splitlines() == ["Other : 1", "Later : 0", "AC8MouseAim : 1"]
    run(installed, "--uninstall")
    assert not installed.exists() and not record.exists()
    assert not proxy.exists() and not parked.exists()
    assert settings.read_bytes() == original and mods.read_text().splitlines() == ["Other : 1", "Later : 0"]

    # The running Setup is locked until exit. Check the exact inactive image,
    # then the cleanup on reinstall and preservation of an older original.
    image = setup.read_bytes()
    retired = installed.with_name("Setup." + hashlib.sha256(image).hexdigest() + ".bak")
    assert retired.read_bytes() == image
    prior = b"an older, tracked Setup"
    original_setup = b"pre-existing original Setup"
    original_path = "original/" + PACK + "/Setup.exe"
    put(base / "backup" / original_path, original_setup)
    put(installed, prior)
    previous = dict(path=PACK + "/Setup.exe", hash=hashlib.sha256(prior).hexdigest(),
                    original=original_path, mutable=False)
    put(record, json.dumps(dict(empty, files=[previous])).encode())
    run(setup, "--install", "0", "1", "0")
    assert installed.read_bytes() == image and not retired.exists()

    # A different file at the backup name must survive both installation
    # and removal. A failed removal must roll back all earlier deletions.
    put(retired, b"unrelated")
    run(setup, "--install", "0", "1", "0")
    assert retired.read_bytes() == b"unrelated"
    run(installed, "--uninstall", expected=1)
    assert retired.read_bytes() == b"unrelated" and installed.read_bytes() == image
    assert record.is_file() and proxy.is_file()
    retired.rename(retired.with_name("unrelated.txt"))
    run(installed, "--install", "0", "0", "0")
    assert not record.exists() and not proxy.exists()
    assert retired.read_bytes() == image and installed.read_bytes() == original_setup
    assert settings.read_bytes() == original and mods.read_text().splitlines() == ["Other : 1", "Later : 0"]


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(dir=TESTS, prefix="installed_") as temporary:
        base = Path(temporary).resolve()
        assert base.parent == TESTS and base.name.startswith("installed_")
        exercise(base)
    print("PASS installed Setup, module change, disabled script, suspended rollback, settings, "
          "removal, exact backup cleanup, collision protection and original Setup restoration")
