#!/usr/bin/env python3
"""Check the desktop and shared English/Russian XML resources offline."""
import argparse
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET


def xml(path, tag):
    try:
        root = ET.parse(path).getroot()
    except ET.ParseError as exc:
        raise ValueError(f"{path.name}: {exc}") from exc
    if root.tag != tag:
        raise ValueError(f"{path.name}: expected <{tag}>, got <{root.tag}>")
    return root


def entries(path, texts=False, key="ID"):
    root = xml(path, "Texts" if texts else "RDB")
    rows = {}
    for row in root.findall("RS" if texts else "Entries/Entry"):
        value = row.get(key, "")
        if not re.fullmatch(r"[0-9]+", value):
            raise ValueError(f"{path.name}: invalid {key} {value!r}")
        number = int(value)
        if number in rows:
            raise ValueError(f"{path.name}: duplicate {key} {number}")
        rows[number] = row
    if not rows:
        raise ValueError(f"{path.name}: no entries")
    return rows


def required_ids(path):
    source = re.sub(r"//[^\n]*|/\*.*?\*/", "", path.read_text(encoding="utf-8-sig"), flags=re.S)
    ids = {name: int(value) for name, value in re.findall(r"\b(rs_\w+)\s*=\s*(\d+)\b", source)}
    if "rs_Last" not in ids or max(ids.values()) != ids["rs_Last"]:
        raise ValueError("RS.cs: missing or inconsistent rs_Last")
    # Diary and randomized item names use every ID between their endpoints.
    # Global rs_First/rs_Last include intentional holes between those ranges.
    required = set(ids.values())
    for name, start in ids.items():
        if name.endswith("_First") and name != "rs_First":
            end = ids.get(name[:-5] + "Last", -1)
            if end < start:
                raise ValueError(f"RS.cs: invalid range starting at {name}")
            required.update(range(start, end + 1))
    return ids, required


def signature(text, grammar):
    # ShowTextRes uses NWGameSpace.ParseMessage for prayer and sacrifice.
    # Other rows use positional .NET arguments, which translators can reorder.
    slots = set()
    nouns = 0
    for match in re.finditer(r"\{\{|\}\}|\{([^{}]*)\}|[{}]", text):
        if match[0] in ("{{", "}}"):
            continue
        token = match[1] or ""
        numeric = re.fullmatch(r"(\d+)(?:, *-?\d+)?(?::.*)?", token)
        if numeric:
            slots.add(int(numeric[1]))
        elif grammar and re.fullmatch(r"noun_[sp]_[adginp]|%s", token):
            nouns += 1
        else:
            raise ValueError(f"invalid placeholder {match[0]!r}")
    if grammar:
        if nouns == 2 and not slots:
            slots = {0, 1}
        elif nouns or slots != {0, 1}:
            raise ValueError("expected two prayer or sacrifice arguments")
    return slots, text.count("#self#")


def topic_signature(topic, where, errors):
    if not topic.findtext("Answer", "").strip():
        errors.append(f"{where}: missing answer")
    return (topic.findtext("Condition", "").strip(), topic.findtext("Action", "").strip(),
            [topic_signature(child, where, errors) for child in topic.findall("Topic")])


def check(root):
    langs = root / "languages"
    ids, required = required_ids(root / "project/Game/RS.cs")
    db = entries(root / "resources/RDatabase.xml", key="GUID")
    names = {i for i, row in db.items() if row.get("Kind") != "ek_EventHandler"}
    prefixes = [row.get("prefix") for row in xml(langs / "langs.xml", "langs").findall("lang")]
    grammar = {ids.get("rs_PraysTo"), ids.get("rs_ItemSacrificed")}
    errors, warnings = [], []
    signatures = {}
    for lang in ("en", "ru"):
        if prefixes.count(lang) != 1:
            errors.append(f"langs.xml: expected one {lang} registration")
        for kind, expected, field in [("texts", required, "Text"), ("db", names, "Name")]:
            path = langs / f"{lang}_{kind}.xml"
            rows = entries(path, kind == "texts")
            for label, diff in [("missing", expected - rows.keys()), ("unexpected", rows.keys() - expected)]:
                if diff:
                    errors.append(f"{path.name}: {label} IDs {sorted(diff)}")
            for number, row in rows.items():
                where = f"{path.name} ID {number}"
                value = row.findtext(field, "").strip()
                if len(row.findall(field)) != 1 or not value:
                    errors.append(f"{where}: expected one nonempty {field}")
                    continue
                if kind == "texts" and number == ids.get("rs_Reserved"):
                    continue
                if lang == "ru" and re.search("[a-zA-Z]", value) and not re.search("[а-яА-ЯёЁ]", value):
                    warnings.append(f"{where}: check translation of {value!r}")
                if kind == "db":
                    continue
                try:
                    args = signature(value, number in grammar)
                except ValueError as exc:
                    errors.append(f"{where}: {exc}")
                    continue
                if signatures.setdefault(number, args) != args:
                    errors.append(f"{where}: placeholders differ from English")
            if kind == "db":
                markers = [i for i, row in rows.items() if row.findtext("Desc", "").strip() == "intobj"]
                if markers:
                    warnings.append(f"{path.name}: intobj descriptions {markers}")

    dialogs = {el.get("ExtFile") for row in db.values() for el in row.findall("Dialog") if el.get("ExtFile")}
    count = 0
    for suffix in sorted(dialogs):
        scripts = {}
        for lang in ("ru", "en"):
            path = langs / (lang + suffix)
            conversations = xml(path, "Dialog").findall("Conversation")
            if lang == "ru":
                count += len(conversations)
            if not conversations:
                errors.append(f"{path.name}: no conversations")
            scripts[lang] = []
            for conversation in conversations:
                topics = conversation.findall("Topic")
                # Merchant and guard topics can supply an answer without a phrase.
                where = f"{path.name}: {conversation.get('Name')!r}"
                if not topics:
                    errors.append(f"{where}: missing topic")
                # A commented script can suppress a reply. Quest actions can be nested.
                scripts[lang].append([topic_signature(t, where, errors) for t in topics])
        if scripts["en"] != scripts["ru"]:
            errors.append(f"{suffix}: topic counts, conditions or actions differ between languages")
    print(f"Expected per language: {len(required)} texts, {len(names)} names. "
          f"Russian dialogues: {len(dialogs)} files, {count} conversations.")
    for message in warnings:
        print("warning:", message)
    for message in errors:
        print("error:", message, file=sys.stderr)
    print(f"{len(errors)} errors, {len(warnings)} warnings")
    return int(bool(errors))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1],
                        help="repository root (defaults to the checkout containing this script)")
    try:
        sys.exit(check(parser.parse_args().root))
    except (OSError, ValueError) as exc:
        sys.exit(f"error: {exc}")
