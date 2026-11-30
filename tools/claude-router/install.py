# -*- coding: utf-8 -*-
"""
Instalacja routera modeli w GLOBALNYM ~/.claude (dziala we wszystkich projektach).

  python install.py            - instaluj / zaktualizuj (kopie + hooki w ~/.claude/settings.json)
  python install.py --usun     - odinstaluj (usuwa hooki, agentow i skille routera; dziennik zostaje)

Przed pierwsza zmiana settings.json robi kopie settings.json.router-bak (potem jej nie nadpisuje).
Na drugim komputerze: git pull, potem to samo polecenie.
"""
import json
import os
import shutil
import sys

SRC = os.path.dirname(os.path.abspath(__file__))
CLAUDE = os.path.join(os.path.expanduser("~"), ".claude")
SETTINGS = os.path.join(CLAUDE, "settings.json")
ROUTER_DIR = os.path.join(CLAUDE, "router")
SCRIPT = os.path.join(ROUTER_DIR, "router.py")
AGENTS = ["czytacz", "rzemieslnik", "architekt", "recenzent"]
SKILLS = ["router", "wynik", "router-raport", "tanio", "mocno"]
MARK = SCRIPT.replace("\\", "/")   # pelna sciezka naszego skryptu - po niej rozpoznajemy nasze hooki


def load_settings():
    if not os.path.exists(SETTINGS):
        return {}
    with open(SETTINGS, encoding="utf-8") as f:
        return json.load(f)


def save_settings(s):
    # kopia tylko raz: trzyma ustawienia sprzed pierwszej instalacji routera
    if os.path.exists(SETTINGS) and not os.path.exists(SETTINGS + ".router-bak"):
        shutil.copy2(SETTINGS, SETTINGS + ".router-bak")
    with open(SETTINGS, "w", encoding="utf-8") as f:
        json.dump(s, f, indent=2, ensure_ascii=False)
        f.write("\n")


def strip_ours(hooks):
    """Usuwa nasze wpisy z hookow, zostawia cudze."""
    for ev in list(hooks.keys()):
        groups = []
        for g in hooks[ev]:
            hs = [h for h in g.get("hooks", []) if MARK not in json.dumps(h)]
            if hs:
                g = dict(g, hooks=hs)
                groups.append(g)
        if groups:
            hooks[ev] = groups
        else:
            del hooks[ev]


def hook(arg):
    py = sys.executable.replace("\\", "/")
    return {"type": "command", "command": py, "args": [SCRIPT.replace("\\", "/"), arg], "timeout": 15}


def install():
    os.makedirs(ROUTER_DIR, exist_ok=True)
    shutil.copy2(os.path.join(SRC, "router.py"), SCRIPT)
    os.makedirs(os.path.join(CLAUDE, "agents"), exist_ok=True)
    for a in AGENTS:
        shutil.copy2(os.path.join(SRC, "agents", a + ".md"), os.path.join(CLAUDE, "agents", a + ".md"))
    for s in SKILLS:
        dst = os.path.join(CLAUDE, "skills", s)
        os.makedirs(dst, exist_ok=True)
        shutil.copy2(os.path.join(SRC, "skills", s, "SKILL.md"), os.path.join(dst, "SKILL.md"))
    mode = os.path.join(ROUTER_DIR, "tryb.txt")
    if not os.path.exists(mode):
        with open(mode, "w", encoding="utf-8") as f:
            f.write("cien")
    s = load_settings()
    hooks = s.setdefault("hooks", {})
    strip_ours(hooks)
    hooks.setdefault("UserPromptSubmit", []).append({"hooks": [hook("prompt")]})
    hooks.setdefault("Stop", []).append({"hooks": [hook("stop")]})
    save_settings(s)
    # wspolny dziennik wszystkich komputerow: domyslnie OneDrive\ClaudeRouter (jesli jest OneDrive,
    # a wspolny folder nie byl jeszcze ustawiony). Kazdy komputer pisze do wlasnego pliku.
    od = os.environ.get("OneDrive") or os.environ.get("OneDriveConsumer")
    # Nie wlacza ponownie, jesli Jeff go wylaczyl (wspolny-wylaczony.txt).
    if (od and os.path.isdir(od) and not os.path.exists(os.path.join(ROUTER_DIR, "wspolny.txt"))
            and not os.path.exists(os.path.join(ROUTER_DIR, "wspolny-wylaczony.txt"))):
        import subprocess
        rc = subprocess.call([sys.executable, SCRIPT, "wspolny", os.path.join(od, "ClaudeRouter")])
        if rc != 0:
            print("UWAGA: wspolny dziennik NIE zostal ustawiony (kod %d) - uruchom install.py ponownie" % rc)
    print("Zainstalowano w %s" % CLAUDE)
    print("  skrypt : %s" % SCRIPT)
    print("  agenci : %s" % ", ".join(AGENTS))
    print("  skille : /" + ", /".join(SKILLS))
    with open(mode, encoding="utf-8") as f:
        print("  tryb   : %s" % f.read().strip())


def uninstall():
    s = load_settings()
    if "hooks" in s:
        strip_ours(s["hooks"])
        if not s["hooks"]:
            del s["hooks"]
        save_settings(s)
    for a in AGENTS:
        p = os.path.join(CLAUDE, "agents", a + ".md")
        if os.path.exists(p):
            os.remove(p)
    for sk in SKILLS:
        p = os.path.join(CLAUDE, "skills", sk)
        if os.path.isdir(p):
            shutil.rmtree(p)
    if os.path.exists(SCRIPT):
        os.remove(SCRIPT)
    print("Odinstalowano. Dziennik zostal w %s" % ROUTER_DIR)


if __name__ == "__main__":
    if "--usun" in sys.argv:
        uninstall()
    else:
        install()
