"""Words behind a comma that name a part, a cut or a pack of the food in front, not a second one."""

from __future__ import annotations

# A word that alone names a part, a cut or a kind of the food in front of it, not a second food:
# "Limetten, Saft", "Lachs, Filet", "Butter, Flocken".
_PART_WORDS = """
    abrieb bio blatt blätter blättchen brust brüste dip filet filets
    fleisch flocken form fruchtfleisch grün hals haut huft hüfte julienne keule keulen kern
    kerne knolle knollen körner mark mühle nadeln natur nuggets pulver püree rinde
    röschen rücken saft samen schale schalen schenkel schnitzel schote schoten schulter
    stange stangen steak steaks stiel stiele streifen stück stücke tranche tranchen vollkorn
    weisse weiße würfel würfeli würfelchen zehe zehen zeste zesten zweig
    zweige cm minute minuten std stunde stunden tag tage tagen woche wochen monat monate monaten
    jahr jahre jahren grad flüssig abtropfgewicht zimmertemperatur raumtemperatur
"""
# What the food in front of it is packed in: "Thunfisch, Dose, Saft abgegossen".
_PACK_WORDS = """
    beutel büchse büchsen buechse buechsen dose dosen flasche glas karton packung päckchen
    tetrapak tube
"""
PARTS_OF_A_FOOD = frozenset(f"{_PART_WORDS} {_PACK_WORDS}".split())
