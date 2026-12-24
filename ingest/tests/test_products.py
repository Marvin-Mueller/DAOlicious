"""Products from Open Food Facts (ADR 0032): barcodes, label lines, claims, storage.

Hand-written fixtures in the shape of the Open Food Facts API v2; no network, no scorer.
"""

from __future__ import annotations

import json
import sqlite3

import pytest

from daolicious_ingest import product_import
from daolicious_ingest.products import (
    LACTOSE_FREE_MARK,
    STATE_NO_INGREDIENTS,
    STATE_NOT_FOUND,
    STATE_OK,
    STATE_OTHER_LANGUAGE,
    lookup_code,
    normalise_barcode,
    parse_product,
    split_label,
    upce_to_upca,
)

EAN13 = "4006381333931"
EAN8 = "96385074"
UPC_A = "036000291452"


def _payload(**product: object) -> dict[str, object]:
    return {"status": 1, "code": EAN13, "product": product}


# --- barcodes ---------------------------------------------------------------


def test_valid_barcodes_are_normalised_to_gtin13():
    assert normalise_barcode(EAN13) == EAN13
    assert normalise_barcode(f" {EAN13[:4]} {EAN13[4:]} ") == EAN13
    assert normalise_barcode(UPC_A) == "0" + UPC_A
    assert normalise_barcode(EAN8) == "00000" + EAN8


@pytest.mark.parametrize("code", ["", "abc", "4006381333932", "12345", "40063813339310000"])
def test_invalid_barcodes_are_refused(code):
    with pytest.raises(ValueError):
        normalise_barcode(code)


def test_upce_is_expanded_to_upca_with_a_valid_check_digit():
    # 0 425261 4 -> 0 42100005264 (UPC-E rule for a last digit 0-2), and the other rules.
    assert upce_to_upca("04252614") == "042100005264"
    assert normalise_barcode(upce_to_upca("04252614")) == "0042100005264"
    assert upce_to_upca("01234531") == "012300000451"
    assert upce_to_upca("01234141") == "012340000011"
    assert upce_to_upca("01234561") == "012345000061"
    with pytest.raises(ValueError):
        upce_to_upca("96385074")  # number system 9: an EAN-8, not a UPC-E


def test_ean8_is_looked_up_without_its_padding():
    assert lookup_code(normalise_barcode(EAN8)) == EAN8
    assert lookup_code(EAN13) == EAN13


# --- label lines --------------------------------------------------------------


def test_label_is_split_into_lines_with_nested_ingredients():
    lines = split_label("Zutaten: Tomaten 60 %, Zwiebeln, Gewürze (Pfeffer, Muskat), Salz.")
    assert [line.raw for line in lines] == [
        "Tomaten",
        "Zwiebeln",
        "Gewürze",
        "Pfeffer",
        "Muskat",
        "Salz",
    ]
    assert lines[0].percent == 60.0
    assert [line.nested for line in lines] == [False, False, False, True, True, False]


def test_ingredients_nested_two_levels_deep_are_kept():
    lines = split_label("Gewürze (Pfeffer, Paprika (Tomate)), Salz")
    assert [(line.raw, line.nested) for line in lines] == [
        ("Gewürze", False),
        ("Pfeffer", True),
        ("Paprika", True),
        ("Tomate", True),
        ("Salz", False),
    ]
    chocolate = split_label(
        "Schokolade 20 % (Zucker, Vollmilchpulver (Milch), Emulgator (Sojalecithin)), Mehl"
    )
    assert [line.raw for line in chocolate] == [
        "Schokolade",
        "Zucker",
        "Vollmilchpulver",
        "Milch",
        "Emulgator",
        "Sojalecithin",
        "Mehl",
    ]
    assert chocolate[0].percent == 20.0


def test_a_bracket_that_only_qualifies_its_parent_is_no_line():
    lines = split_label("Milch (3,5 % Fett), Zartbitter (mind. 50 % Kakao), Zucker")
    assert [(line.raw, line.percent) for line in lines] == [
        ("Milch", None),
        ("Zartbitter", None),
        ("Zucker", None),
    ]
    # A share inside a list of several ingredients is still a share.
    nested = split_label("Füllung (Zucker, Haselnüsse 13 %)")
    assert nested[2].raw == "Haselnüsse"
    assert nested[2].percent == 13.0


def test_only_a_printed_percentage_counts_and_allergen_marks_are_removed():
    lines = split_label("_Milch_ 3,5 %; Zucker")
    assert lines[0].raw == "Milch"
    assert lines[0].percent == 3.5
    assert lines[1].percent is None


def test_estimated_percentages_are_never_used():
    product = parse_product(
        EAN13,
        _payload(
            lang="de",
            ingredients_text_de="Wasser, Zucker",
            ingredients=[{"text": "Wasser", "percent_estimate": 80}],
        ),
    )
    assert all(line.percent is None for line in product.lines)


# --- states -------------------------------------------------------------------


def test_unknown_barcode_is_not_found():
    assert parse_product(EAN13, None).state == STATE_NOT_FOUND
    assert parse_product(EAN13, {"status": 0}).state == STATE_NOT_FOUND


def test_missing_list_and_foreign_list_are_not_rated():
    assert parse_product(EAN13, _payload(lang="de")).state == STATE_NO_INGREDIENTS
    french = parse_product(EAN13, _payload(lang="fr", ingredients_text="lait, sucre"))
    assert french.state == STATE_OTHER_LANGUAGE
    assert french.lines == []


def test_german_main_text_counts_when_the_de_copy_is_missing():
    product = parse_product(EAN13, _payload(lang="de", ingredients_text="Milch, Zucker"))
    assert product.state == STATE_OK
    assert [line.raw for line in product.lines] == ["Milch", "Zucker"]


def test_name_brand_quantity_traces_and_date_are_kept():
    product = parse_product(
        EAN13,
        _payload(
            product_name_de="Tomatensauce",
            brands="Hausmarke, Andere",
            quantity="400 g",
            ingredients_text_de="Tomaten",
            traces_tags=["en:nuts", "en:milk", "en:something-else", "en:milk"],
            last_modified_t=1765152000,
        ),
    )
    assert (product.name, product.brand, product.quantity) == ("Tomatensauce", "Hausmarke", "400 g")
    assert product.traces == ["Milk", "TreeNuts"]
    assert product.source_modified == "2025-12-08"


def test_wheat_and_buckwheat_traces_come_from_the_printed_statement():
    product = parse_product(
        EAN13,
        _payload(
            ingredients_text_de="Reismehl, Salz. Kann Spuren von Weizen und Buchweizen enthalten.",
            traces_tags=["en:gluten"],
        ),
    )
    assert product.traces == ["Buckwheat", "Gluten", "Wheat"]
    assert [line.raw for line in product.lines] == ["Reismehl", "Salz"]


def test_a_label_with_only_a_statement_has_no_ingredients_but_keeps_the_traces():
    product = parse_product(EAN13, _payload(ingredients_text_de="Kann Spuren von Sesam enthalten."))
    assert product.state == STATE_NO_INGREDIENTS
    assert product.traces == ["Sesame"]


# --- lactose-free claim (ADR 0032, item 9) -----------------------------------------


@pytest.mark.parametrize(
    "extra",
    [
        {"labels_tags": ["en:no-lactose"], "product_name_de": "Milch"},
        {"product_name_de": "Laktosefreie Vollmilch"},
        {"product_name_de": "Joghurt nature", "ingredients_text_de": "Milch, Laktase"},
    ],
)
def test_lactose_free_claim_marks_the_lines(extra):
    fields = {"ingredients_text_de": "Vollmilch", **extra}
    product = parse_product(EAN13, _payload(lang="de", **fields))
    assert product.lactose_free_claim
    assert product.lines[0].raw.endswith(LACTOSE_FREE_MARK)


def test_one_lactose_free_line_does_not_mark_the_others():
    product = parse_product(
        EAN13,
        _payload(lang="de", ingredients_text_de="Nudeln, laktosefreier Mozzarella, Sahne, Butter"),
    )
    assert not product.lactose_free_claim
    assert [line.raw for line in product.lines] == [
        "Nudeln",
        "laktosefreier Mozzarella",
        "Sahne",
        "Butter",
    ]


def test_a_line_that_says_lactose_free_gets_no_second_mark():
    product = parse_product(
        EAN13,
        _payload(lang="de", ingredients_text_de="laktosefreie Milch, Laktase"),
    )
    assert product.lactose_free_claim
    assert product.lines[0].raw == "laktosefreie Milch"
    assert product.lines[1].raw.endswith(LACTOSE_FREE_MARK)


def test_regular_milk_keeps_its_lines():
    product = parse_product(
        EAN13, _payload(lang="de", product_name_de="Vollmilch", ingredients_text_de="Vollmilch")
    )
    assert not product.lactose_free_claim
    assert product.lines[0].raw == "Vollmilch"


# --- fetching -----------------------------------------------------------------------


def test_fetch_asks_once_with_fields_and_reads_the_answer():
    calls: list[str] = []

    def get(url: str) -> tuple[int, bytes]:
        calls.append(url)
        return 200, json.dumps(_payload(lang="de")).encode()

    assert product_import.fetch_product(EAN13, get=get)["status"] == 1
    assert len(calls) == 1
    assert f"/product/{EAN13}.json?fields=" in calls[0]


def test_fetch_retries_once_on_a_server_error_and_gives_up_after():
    answers = iter([(503, b""), (503, b"")])
    with pytest.raises(product_import.ProductFetchError):
        product_import.fetch_product(EAN13, get=lambda _: next(answers), pause=lambda _: None)


def test_fetch_treats_404_as_not_found():
    assert product_import.fetch_product(EAN13, get=lambda _: (404, b"{}")) is None


# --- rating and storage ---------------------------------------------------------------


def _fake_score(recipe: dict) -> dict:
    lines = recipe["ingredients"]
    assert recipe["report_unknown"] is True
    assert recipe["full_label"] is True
    assert {line["role"] for line in lines} == {"defining"}
    return {
        "flags": [
            {
                "display_name": "Tomate",
                "canonical_name": "tomate",
                "suggested_substitution": {"to_display": "Kürbis"},
                "alternatives": [{"to_display": "Kürbis"}],
            }
        ],
        "unknown_ingredients": ["e211"],
        "flags_version": 4,
    }


def test_import_rates_every_line_as_load_bearing_and_stores_the_row(tmp_path):
    db = str(tmp_path / "recipes.db")
    body = json.dumps(
        _payload(
            lang="de",
            product_name_de="Tomatensauce",
            ingredients_text_de="Tomaten 80 %, Salz, E 211, Zucker",
            traces_tags=["en:celery"],
        )
    ).encode()

    row = product_import.import_product(
        EAN13, db, get=lambda _: (200, body), score=_fake_score, now=lambda: "2026-12-08T07:00:00"
    )

    assert row["state"] == STATE_OK
    assert row["coverage"] == 0.75
    conn = sqlite3.connect(db)
    stored = conn.execute(
        "SELECT name, state, flags_json, unknown_json, traces_json, coverage, flags_version,"
        " fetched_at FROM products WHERE barcode = ?",
        (EAN13,),
    ).fetchone()
    conn.close()
    name, state, flags, unknown, traces, coverage, version, fetched = stored
    assert (name, state, coverage, version, fetched) == (
        "Tomatensauce",
        STATE_OK,
        0.75,
        4,
        "2026-12-08T07:00:00",
    )
    flag = json.loads(flags)[0]
    assert flag["suggested_substitution"] is None
    assert flag["alternatives"] == []
    assert json.loads(unknown) == ["e211"]
    assert json.loads(traces) == ["Celery"]


def test_a_product_without_list_is_stored_unrated(tmp_path):
    db = str(tmp_path / "recipes.db")

    def no_score(_: dict) -> dict:
        raise AssertionError("must not score")

    row = product_import.import_product(
        EAN13, db, get=lambda _: (404, b""), score=no_score, now=lambda: "2026-12-08T07:00:00"
    )
    assert row["state"] == STATE_NOT_FOUND
    assert row["coverage"] is None


def test_invalid_barcode_writes_nothing(tmp_path):
    db = tmp_path / "recipes.db"
    with pytest.raises(ValueError):
        product_import.import_product("123", str(db), get=lambda _: (200, b"{}"))
    assert not db.exists()


def test_a_refresh_that_is_not_found_keeps_the_stored_answer(tmp_path):
    db = str(tmp_path / "recipes.db")
    body = json.dumps(
        _payload(lang="de", product_name_de="Tomatensauce", ingredients_text_de="Tomaten, Salz")
    ).encode()
    product_import.import_product(
        EAN13, db, get=lambda _: (200, body), score=_fake_score, now=lambda: "2026-06-10T10:00:00"
    )

    row = product_import.import_product(
        EAN13, db, get=lambda _: (404, b""), score=_fake_score, now=lambda: "2026-12-08T07:00:00"
    )

    assert row["state"] == STATE_OK
    conn = sqlite3.connect(db)
    stored = conn.execute(
        "SELECT name, state, fetched_at FROM products WHERE barcode = ?", (EAN13,)
    ).fetchone()
    conn.close()
    assert stored == ("Tomatensauce", STATE_OK, "2026-12-08T07:00:00")
