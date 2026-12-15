#!/usr/bin/env python3
"""Zeigt aus einer trx-Datei, wo ein Testlauf seine Zeit verbringt (Issue #1161).

Aufruf:
  dotnet test tests/SilverAndAsh.Core.Tests -c Debug --logger "trx;LogFileName=lauf.trx" --results-directory <Ordner>
  python tools/testlauf-dauer.py <Ordner>/lauf.trx [--klassen 15] [--tests 20] [--lang 60]

Ausgabe: Gesamtdauer, die laengsten Klassen (Summe der Testzeiten), die laengsten einzelnen Tests, die Tests ab
--lang Sekunden mit Start und Ende (Sekunden seit Laufbeginn; ein spaeter Start eines langen Tests zeigt einen
Schwanz, in dem nur noch ein Prozessor arbeitet) und die Zahl der gleichzeitig laufenden Tests je Minute.
"""
import argparse
import datetime
import re
import xml.etree.ElementTree as ET

NS = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"


def zeit(text):
    return datetime.datetime.fromisoformat(re.sub(r"(\.\d{6})\d+", r"\1", text))


def lesen(pfad):
    wurzel = ET.parse(pfad).getroot()
    klassen = {u.get("id"): u.find(NS + "TestMethod").get("className").split(".")[-1] for u in wurzel.iter(NS + "UnitTest")}
    zeilen = []
    for r in wurzel.iter(NS + "UnitTestResult"):
        h, m, s = r.get("duration").split(":")
        zeilen.append((zeit(r.get("startTime")), zeit(r.get("endTime")), int(h) * 3600 + int(m) * 60 + float(s),
                       klassen[r.get("testId")], r.get("testName")))
    return zeilen


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("trx")
    p.add_argument("--klassen", type=int, default=15)
    p.add_argument("--tests", type=int, default=20)
    p.add_argument("--lang", type=float, default=60)
    a = p.parse_args()
    z = lesen(a.trx)
    t0 = min(x[0] for x in z)
    ende = max(x[1] for x in z)
    print(f"{len(z)} Tests, Gesamtdauer {(ende - t0).total_seconds():.0f} s, Summe der Testzeiten {sum(x[2] for x in z):.0f} s")
    summe, zahl = {}, {}
    for _, _, d, k, _ in z:
        summe[k] = summe.get(k, 0) + d
        zahl[k] = zahl.get(k, 0) + 1
    print("\nLaengste Klassen:")
    for k in sorted(summe, key=lambda k: -summe[k])[: a.klassen]:
        print(f"  {k:42s} {zahl[k]:5d} Tests {summe[k]:7.1f} s")
    print("\nLaengste Tests:")
    for _, _, d, k, n in sorted(z, key=lambda x: -x[2])[: a.tests]:
        print(f"  {d:7.1f} s {k} {n.split('.')[-1][:70]}")
    print(f"\nTests ab {a.lang:.0f} s (Start -> Ende in s seit Beginn):")
    for s, e, _, k, n in sorted(z):
        if (e - s).total_seconds() >= a.lang:
            print(f"  {(s - t0).total_seconds():6.0f} -> {(e - t0).total_seconds():6.0f} {k} {n.split('.')[-1][:60]}")
    print("\nGleichzeitig laufende Tests je Minute (Mitte der Minute):")
    for m in range(int((ende - t0).total_seconds() // 60) + 1):
        t = t0 + datetime.timedelta(seconds=m * 60 + 30)
        print(f"  {m:3d}: {sum(1 for x in z if x[0] <= t <= x[1])}")


if __name__ == "__main__":
    main()
