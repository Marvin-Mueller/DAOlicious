"""Names of a portal's recipes, read back from their addresses (ADR 0094)."""

from __future__ import annotations

import pytest

from daolicious_ingest.web_recipes import name_of, words_of


@pytest.mark.parametrize(
    ("slug", "name"),
    [
        ("lasagne-al-forno", "Lasagne al Forno"),
        ("kuerbis-lasagne-mit-feta", "Kürbis Lasagne mit Feta"),
        ("sauerkraut-mit-rueebli", "Sauerkraut mit Rüebli"),
        ("kraeuterfondue", "Kräuterfondue"),
        ("boeuf-bourguignon", "Boeuf Bourguignon"),
        ("nussguetzli", "Nussguetzli"),
        ("israelischer-salat", "Israelischer Salat"),
        ("michaels-pizza", "Michaels Pizza"),
        ("puerto-rico-reis", "Puerto Rico Reis"),
        ("buenos-aires-steak", "Buenos Aires Steak"),
        ("manuelle-pasta", "Manuelle Pasta"),
        ("spargel-duett", "Spargel Duett"),
        ("blueberry-cake-mit-bluetengebaeck", "Blueberry Cake mit Blütengebäck"),
        ("buendner-fuellung-in-der-huette", "Bündner Füllung in der Hütte"),
        ("ziegenkaese-cr-me-br-l-e", "Ziegenkäse Crème Brûlée"),
        ("marronikuchen-und-mostcr-me", "Marronikuchen und Mostcrème"),
        ("pizza-bianca-ai-funghi", "Pizza Bianca ai Funghi"),
        ("a-ai-kokos-bowl", "Açaí Kokos Bowl"),
        ("t-bone-steak-mit-papaya-salsa", "T Bone Steak mit Papaya Salsa"),
        ("mac-n-cheese", "Mac N Cheese"),
        ("barbecue-sauce", "Barbecue Sauce"),
        ("mangoeis", "Mangoeis"),
        ("schokoeier", "Schokoeier"),
        ("osteuropaeische-teigtaschen", "Osteuropäische Teigtaschen"),
        ("orangensabl-kipferl", "Orangensablé Kipferl"),
        ("genuesische-focaccia", "Genuesische Focaccia"),
        ("revuelto", "Revuelto"),
        ("oeufs-cocotte", "Oeufs Cocotte"),
        ("crostini-mit-pur-e", "Crostini mit Purée"),
        ("kartoffelpur-e", "Kartoffelpurée"),
        ("spargelpur-es", "Spargelpurées"),
        ("kleine-entr-es", "Kleine Entrées"),
        ("kaese-souffl", "Käse Soufflé"),
        ("kuechlein-mit-pralin-kern", "Küchlein mit Praliné Kern"),
        ("caf-mocha", "Café Mocha"),
        ("vegane-pok-bowl", "Vegane Poké Bowl"),
        ("arancini-al-rag", "Arancini al Ragù"),
        ("spaghetti-aglio-e-olio", "Spaghetti Aglio e Olio"),
        ("shepherd-s-pie", "Shepherd's Pie"),
        ("raclette-tour-d-europe", "Raclette Tour d'Europe"),
    ],
)
def test_an_address_reads_like_the_dish(slug: str, name: str) -> None:
    assert name_of(f"https://fooby.ch/de/rezepte/1/{slug}") == name


@pytest.mark.parametrize(
    "slug", ["r-mmegr-t-norwegisches-porridge", "pat-e-maison", "s-dai", "jam-n"]
)
def test_a_name_with_letters_nobody_can_guess_is_left_out(slug: str) -> None:
    assert name_of(f"https://fooby.ch/de/rezepte/1/{slug}") is None


def test_an_address_of_hyphens_only_has_no_name() -> None:
    assert name_of("https://fooby.ch/de/rezepte/123/-") is None


def test_words_are_folded_like_the_search_of_the_app_does() -> None:
    # Same pairs as WebRecipeSearchTests.TheIngest_FoldsNamesLikeTheSearch.
    assert words_of("Käse-Spätzle") == "kase spatzle"
    assert words_of("Boeuf à la Crème Brûlée") == "bouf a la creme brulee"
    assert words_of("Süsse Grüsse, 2 Stück") == "susse grusse 2 stuck"
