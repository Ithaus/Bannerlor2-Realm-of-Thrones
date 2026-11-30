---
name: router-raport
description: Zestawienie z dziennika routera - poziomy, koszt na zadanie, wyniki ok/poprawki, kategorie.
disable-model-invocation: true
allowed-tools: Bash
model: haiku
effort: low
---

Uruchom: `python ~/.claude/router/router.py raport`
Pokaz tabele w bloku kodu. Pod spodem najwyzej trzy zdania po polsku, tylko z liczb w tabeli:
gdzie najwiecej kosztu, ktory poziom ma najwiecej poprawek. Nie zgaduj przyczyn i nie zmieniaj progow sam.
