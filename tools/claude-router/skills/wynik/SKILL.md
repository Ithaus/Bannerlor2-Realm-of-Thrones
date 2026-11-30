---
name: wynik
description: Zapisz wynik ostatniego zadania tej rozmowy w dzienniku routera - ok albo poprawki - do korekty progow.
argument-hint: "ok|poprawki [krotka uwaga]"
disable-model-invocation: true
allowed-tools: Bash
model: haiku
effort: low
---

Wynik zapisal juz hook routera (zna id tej rozmowy). Uruchom tylko:
`python ~/.claude/router/router.py ostatni-wynik`
i pokaz ostatni wynik reczny jednym zdaniem (wynik reczny zastepuje automatyczny). Jesli argument nie byl "ok" ani "poprawki", przypomnij skladnie:
/wynik ok  albo  /wynik poprawki [uwaga]. Nic wiecej nie rob.
