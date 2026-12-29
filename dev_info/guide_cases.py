#!/usr/bin/env python3
"""Select guide experiments and check their evidence in an isolated Tier B log."""
import argparse
from dataclasses import dataclass
from pathlib import Path
import re
import subprocess
import sys
from xml.etree import ElementTree

DEV = Path(__file__).resolve().parent
TESTS = DEV.parent / "project/NWR.Tests"


@dataclass(frozen=True)
class Case:
    key: str
    pages: str
    topics: tuple
    experiment: str
    evidence: str

    @property
    def automated(self):
        return "." in self.evidence


def registered():
    project = ElementTree.parse(TESTS / "NWR.Tests.csproj")
    names = set()
    guide = set()
    for node in project.iterfind(".//{*}Compile"):
        path = TESTS / node.attrib["Include"].replace("\\", "/")
        if not path.is_file():
            continue
        code = path.read_text(encoding="utf-8-sig")
        # Tier B fixtures are public. Ignore private helper classes inside them.
        fixture = r"^\s*public (?:sealed )?class (\w+)"
        sections = re.split(fixture, code, flags=re.M)
        for cls, body in zip(sections[1::2], sections[2::2]):
            for test in re.findall(r"\[Test\]\s*public void (\w+)\s*\(\s*\)", body):
                name = cls + "." + test
                names.add(name)
                if path.parent == TESTS / "Guide":
                    guide.add(name)
    return names, guide


def parse(source, known, required):
    rows = []
    ids, linked = set(), set()
    for line, raw in enumerate(source.splitlines(), 1):
        if not raw.startswith("|") or raw.startswith(("| ID |", "| ---")):
            continue
        fields = [s.strip() for s in raw.split("|")[1:-1]]
        if not raw.endswith("|") or len(fields) != 5 or not all(fields):
            raise ValueError(f"line {line}: expected five nonempty columns")
        key, pages, tags, experiment, evidence = fields
        if key in ids or not re.fullmatch(r"[A-Z]+-\d{2,}", key):
            raise ValueError(f"line {line}: invalid or repeated ID {key}")
        ids.add(key)
        for span in pages.split(","):
            if not re.fullmatch(r"\d+(-\d+)?", span):
                raise ValueError(f"{key}: invalid pages {pages}")
            limits = list(map(int, span.split("-")))
            if not 1 <= limits[0] <= limits[-1] <= 64:
                raise ValueError(f"{key}: invalid pages {pages}")
        topics = tuple(tags.split())
        if not all(re.fullmatch("[a-z-]+", tag) for tag in topics):
            raise ValueError(f"{key}: invalid topics {tags}")
        if evidence in known:
            if evidence in linked:
                raise ValueError(f"{key}: repeated test, combine its topics instead")
            linked.add(evidence)
        elif not re.fullmatch(r"(Next|Compare)( #\d+)?", evidence):
            raise ValueError(f"{key}: unknown test or status {evidence}")
        rows.append(Case(key, pages, topics, experiment, evidence))
    if not rows or required - linked:
        raise ValueError("empty register or missing Guide tests: " + ", ".join(sorted(required - linked)))
    return rows


def report(rows, log):
    passed = set(re.findall(r"^OK  (\w+\.\w+)$", log, re.M))
    failed = set(re.findall(r"^FAIL (\w+\.\w+)(?=:|$)", log, re.M))
    tests = {r.evidence for r in rows if r.automated}
    missing = tests - passed - failed
    completed = passed - failed
    for tag in sorted({tag for r in rows for tag in r.topics}):
        group = [r for r in rows if tag in r.topics]
        linked = {r.evidence for r in group if r.automated}
        print(f"{tag:12} {len(linked & completed):2}/{len(linked):2} passed, "
              f"{len(group) - len(linked):2} open")
    for row in rows:
        if row.evidence in failed or row.evidence in missing:
            print("FAIL" if row.evidence in failed else "UNSEEN", row.key, row.evidence)
    print(f"{len(tests & completed)}/{len(tests)} selected methods passed, "
          f"{len(tests & failed)} failed, {len(missing)} unseen")
    return 0 if tests and not (tests & failed or missing) else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--topic", action="append", default=[], help="repeat for the union of topics")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true", help="validate links and show totals only")
    mode.add_argument("--next", action="store_true", help="show unimplemented experiments")
    mode.add_argument("--run", action="store_true", help="run matching fixtures once in a scratch world")
    mode.add_argument("--report", type=Path, metavar="HEADLESS.LOG", help="check an existing log")
    args = parser.parse_args()
    try:
        rows = parse((DEV / "guide-cases.md").read_text(), *registered())
    except (ValueError, OSError) as error:
        parser.error(str(error))
    topics = sorted({t for row in rows for t in row.topics})
    if set(args.topic) - set(topics):
        parser.error("choose topics from " + ", ".join(topics))
    if args.topic:
        rows = [r for r in rows if set(args.topic).intersection(r.topics)]
    methods = [r.evidence for r in rows if r.automated]
    queued = sum(r.evidence.startswith("Next") for r in rows)
    print(f"{len(rows)} cases, {len(methods)} linked tests, {queued} next, "
          f"{len(rows)-len(methods)-queued} to compare", flush=True)
    if args.check:
        print("Topics:", ", ".join(sorted({t for r in rows for t in r.topics})))
        return 0
    log = args.report
    if args.run:
        fixtures = sorted({m.split(".")[0] for m in methods})
        if not fixtures:
            parser.error("no automated cases in selection")
        command = [sys.executable, str(DEV / "validate_gameplay.py"), "--compact", "--fixtures", *fixtures]
        with subprocess.Popen(command, text=True, stdout=subprocess.PIPE) as process:
            for line in process.stdout:
                print(line, end="", flush=True)
                if line.startswith("Validation directory: "):
                    log = Path(line.partition(": ")[2].strip()) / "headless.log"
        if process.returncode or not log:
            return process.returncode or 1
    if log:
        try:
            return report(rows, log.read_text(errors="replace"))
        except OSError as error:
            parser.error(str(error))
    for r in rows:
        if not args.next or not r.automated:
            print(f"{r.key} ({r.pages}) {r.experiment} [{r.evidence}]")
    return 0


if __name__ == "__main__":
    sys.exit(main())
