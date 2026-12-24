#!/usr/bin/env python3
"""Koddagi har bir T(uz, ru, en) matni hamma tilda borligini tekshiradi."""
import glob, json, os, re, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Sources", "PadDeck")
S = r'("(?:[^"\\]|\\.)*")'
keys, bad = set(), []
for f in glob.glob(root + "/*.swift"):
    if f.endswith(("/Translations.swift", "/Language.swift", "/SelfTest.swift")): continue
    code = open(f, encoding="utf-8").read()
    found = re.findall(r'(?<![A-Za-z])T\(\s*' + S + r'\s*,\s*' + S + r'\s*,\s*' + S, code)
    if len(found) != len(re.findall(r'(?<![A-Za-z])T\(', code)): bad.append(f"{os.path.basename(f)}: o'qib bo'lmagan T(...) bor")
    for uz, ru, en in found:
        if "\\(" in uz + ru + en: bad.append(f"matnda \\(...) bo'lmasin, {{0}} yozing: {en}"); continue
        keys.add(json.loads(en))
table = open(root + "/Translations.swift", encoding="utf-8").read()
for lang, body in re.findall(r"private static let (\w+): \[String: String\] = \[\n(.*?)\n    \]", table, re.S):
    pairs = [tuple(map(json.loads, p)) for p in re.findall(r"^        " + S + ": " + S + ",$", body, re.M)]
    t = dict(pairs)
    if len(t) != len(pairs): bad.append(f"{lang}: takror kalit")
    bad += [f"{lang}: tarjima yo'q: {k}" for k in sorted(keys - t.keys())] + [f"{lang}: ortiqcha: {k}" for k in sorted(t.keys() - keys)]
    bad += [f"{lang}: {{0}} mos emas: {k}" for k, v in t.items() if not v.strip() or sorted(re.findall(r"\{\d\}", k)) != sorted(re.findall(r"\{\d\}", v))]
print("\n".join(bad) or f"tarjimalar butun: {len(keys)} ta matn"); sys.exit(bool(bad))
