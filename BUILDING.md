# Building KoreanAIR AC8 Mod Pack

Use 64-bit Windows, Python 3.9+ and the .NET Framework 4.x C# compiler.
Run `python build_pack.py --launcher-only` to compile the managed launcher.
Run `python build_pack.py --payload-zip Payload.zip` to rebuild Setup with the
supplied release payload. Keep the generated Payload.zip beside Setup.

Building the native component also requires Visual Studio C++ tools and any
local dependencies named by runtime/build_modpack.cmd. The archive includes
the KoreanAIR sources and the campaign dialogue dictionary. Game files and
third-party mod packages are obtained separately.
