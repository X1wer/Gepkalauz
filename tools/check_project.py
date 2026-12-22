# SPDX-FileCopyrightText: 2026 Gépkalauz contributors
# SPDX-License-Identifier: GPL-3.0-or-later
"""Project checks that the compiler does not make.

Run: python -X utf8 -I tools/check_project.py

1. The Hungarian and English texts have the same keys, none is empty, and every key the code or the XAML asks for
   exists (also the composed ones: "Section_" + kind, where the members of the enum are read from the source).
   Texts that nothing asks for are reported too.
2. The placeholders ({0}, {1}...) of each text are the same in both languages.
3. The promises of the program hold in the source: no network access, nothing is written to the registry, no
   administrator rights are asked for, and the program references no packages.
4. C# sources have no \\uXXXX escape above U+007F (tools may turn them into raw characters; a raw U+2028 breaks the
   line for the compiler).
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = ROOT / "src"
errors: list[str] = []


def load(lang: str) -> dict[str, str]:
    path = SRC / "Gepkalauz.Core" / "Localization" / f"Strings.{lang}.json"
    return json.loads(path.read_text(encoding="utf-8"))


sources = {p: p.read_text(encoding="utf-8") for p in SRC.rglob("*")
           if p.suffix in (".cs", ".xaml") and not {"obj", "bin"} & set(p.parts)}
code = "\n".join(sources.values())

# 1-2. Texts.
hu, en = load("hu"), load("en")
for missing in sorted(set(hu) - set(en)):
    errors.append(f"missing in English: {missing}")
for missing in sorted(set(en) - set(hu)):
    errors.append(f"missing in Hungarian: {missing}")
for lang, texts in (("hu", hu), ("en", en)):
    errors += [f"empty text: {lang} {key}" for key, value in texts.items() if not value.strip()]
for key in sorted(set(hu) & set(en)):
    a, b = (sorted(set(re.findall(r"\{\d+", t[key]))) for t in (hu, en))
    if a != b:
        errors.append(f"placeholders differ in {key}: hu {a} en {b}")

# A key is any "Word_Word" text in the code whose first word starts one of the known keys.
prefixes = {k.split("_")[0] for k in hu}
used = {k for k in re.findall(r"\"([A-Z][A-Za-z]+_[A-Z]\w*)\"", code) if k.split("_")[0] in prefixes}
used |= set(re.findall(r"\{l:T (\w+_\w+)\}", code))
composed = {"Section_": "SectionKind", "DeviceGroup_": "DeviceGroup", "Shape_": "ComputerShape", "Health_": "DiskHealth",
            "Volume_": "VolumeKind", "Network_": "NetworkKind", "Share_": "ShareScope"}
# Members that never reach the text (the code handles them before).
silent = {"Shape_Unknown", "Health_Unknown", "DeviceGroup_Printer"}
for start in sorted(set(re.findall(r"\"([A-Z][A-Za-z]+_)\" \+", code)) - set(composed) - {"Folder_"}):
    errors.append(f"composed key not covered by this check: {start}")
for prefix, enum in composed.items():
    members = re.search(rf"enum {enum} \{{([^}}]+)\}}", code)
    if members is None:
        errors.append(f"enum not found: {enum}")
        continue
    used |= {prefix + m.strip() for m in members.group(1).split(",")} - (silent - set(hu))
used |= {k for k in hu if k.startswith("Folder_")}
errors += [f"used but not defined: {key}" for key in sorted(used - set(hu))]
errors += [f"defined but not used: {key}" for key in sorted(set(hu) - used)]

# 3. Promises.
forbidden = {
    "network access": r"\bHttpClient\b|System\.Net\.(?:Http|WebSockets|Mail)|\bnew Socket\(|\bSocketsHttpHandler\b|\bWebRequest\b|\bWebClient\b|\bTcpClient\b|\bUdpClient\b|\bDns\.",
    "writing to the registry": r"\.SetValue\(\"|\bCreateSubKey\b|\bDeleteSubKey|\bDeleteValue\b|OpenSubKey\([^)]*,\s*(?:writable:\s*)?true",
    "asking for administrator rights": r"\brunas\b|requireAdministrator|highestAvailable",
}
for path, text in {**sources, **{p: p.read_text(encoding="utf-8") for p in SRC.rglob("*.manifest") if not {"obj", "bin"} & set(p.parts)}}.items():
    for what, pattern in forbidden.items():
        for m in re.finditer(pattern, text):
            errors.append(f"{path.relative_to(ROOT)}:{text.count(chr(10), 0, m.start()) + 1}: {what}: {m.group(0)}")
for csproj in SRC.rglob("*.csproj"):
    if "<PackageReference" in csproj.read_text(encoding="utf-8"):
        errors.append(f"{csproj.name}: the program must not reference packages")

# 4. Escapes.
for path, text in sources.items():
    for n, line in enumerate(text.splitlines(), 1):
        for m in re.finditer(r"(?<!\\)\\u([0-9A-Fa-f]{4})", line):
            if path.suffix == ".cs" and int(m.group(1), 16) > 0x7F:
                errors.append(f"{path.relative_to(ROOT)}:{n}: \\u{m.group(1)} escape (compare with the number instead)")

if errors:
    print("\n".join(errors))
    sys.exit(1)
print(f"ok: {len(hu)} texts in both languages; no network, registry writing, administrator rights or packages in the source")
