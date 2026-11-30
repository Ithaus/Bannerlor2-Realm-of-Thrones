---
name: router
description: Router modeli - pokaz albo ustaw tryb (cien / aktywny / wylaczony), wspolny dziennik komputerow albo sprawdz klasyfikacje zadania. Uzycie /router, /router aktywny, /router wspolny, /router test <zadanie>.
argument-hint: "[cien|aktywny|wylaczony|wspolny [folder|wylacz]|test <zadanie>]"
disable-model-invocation: true
allowed-tools: Bash
model: haiku
effort: low
---

Argumenty: $ARGUMENTS

- Jesli argumenty sa puste albo to jedno ze slow cien / aktywny / wylaczony, uruchom:
  `python ~/.claude/router/router.py tryb $ARGUMENTS`
- Jesli zaczynaja sie od "wspolny", uruchom: `python ~/.claude/router/router.py wspolny <reszta argumentow>`
- Jesli zaczynaja sie od "test", uruchom: `python ~/.claude/router/router.py test <reszta tekstu w cudzyslowie>`

Pokaz wynik bez komentarza. Przy zmianie trybu dodaj jedno zdanie po polsku:
cien = tylko zapis i linijka ROUTER, aktywny = zalecenie trafia tez do Claude'a, wylaczony = hooki nic nie robia.
