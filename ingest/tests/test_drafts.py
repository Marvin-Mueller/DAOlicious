"""Tests for drafts from photos, PDFs, text and social posts (no network, no API)."""

from __future__ import annotations

import io
import json
import sqlite3
from pathlib import Path
from types import SimpleNamespace
from typing import Any

import pytest
from PIL import Image

from daolicious_ingest.draft_media import file_blocks
from daolicious_ingest.extract_draft import (
    DraftError,
    extract,
    main,
    to_draft,
)
from daolicious_ingest.import_draft import draft_recipe_id, import_draft, stored_drafts
from daolicious_ingest.import_recipes import refresh_all
from daolicious_ingest.llm_fixture import streamed
from daolicious_ingest.shrink_photo import MAX_IMAGE_EDGE, shrink_image
from daolicious_ingest.social_caption import SocialPost, fetch_social_post, html_to_text

NOW = "2026-12-07T10:00:00+00:00"

ANSWER = {
    "is_recipe": True,
    "title": "Omas Linsensuppe",
    "ingredients": ["200 g Linsen", " ", "1 Zwiebel"],
    "instructions": ["Zwiebel andünsten.", "Linsen kochen."],
    "prep_time_minutes": 10,
    "cook_time_minutes": None,
    "total_time_minutes": 0,
    "uncertain": ["1 Zwiebel"],
}


class FakeClient:
    """Records the request and answers like the Messages API."""

    def __init__(self, answer: dict[str, Any], stop_reason: str = "end_turn") -> None:
        self.requests: list[dict[str, Any]] = []
        self._answer = answer
        self._stop = stop_reason
        self.beta = SimpleNamespace(
            messages=SimpleNamespace(create=self._create, stream=streamed(self._create))
        )

    def _create(self, **kwargs: Any) -> Any:
        self.requests.append(kwargs)
        block = SimpleNamespace(type="text", text=json.dumps(self._answer))
        return SimpleNamespace(stop_reason=self._stop, content=[block])


def _jpeg(width: int, height: int) -> bytes:
    out = io.BytesIO()
    Image.new("RGB", (width, height), "white").save(out, format="JPEG")
    return out.getvalue()


def _score(recipe: dict[str, Any]) -> dict[str, Any]:
    return {**recipe, "verdict": 1, "verdict_name": "Yellow", "has_unfixable_core": False,
            "flags": []}  # fmt: skip


class _NoRoles:
    def classify(self, recipe: Any, names: Any) -> dict[str, str]:
        return {}


# --- extract_draft ---------------------------------------------------------------------


def test_large_photo_is_shrunk_to_jpeg() -> None:
    data, media_type = shrink_image(_jpeg(4000, 3000))
    assert media_type == "image/jpeg"
    with Image.open(io.BytesIO(data)) as image:
        assert max(image.size) == MAX_IMAGE_EDGE


def test_unreadable_image_is_reported() -> None:
    with pytest.raises(DraftError) as err:
        shrink_image(b"not an image")
    assert err.value.code == "unsupported_file"


def test_file_blocks_for_pdf_and_photo(tmp_path: Path) -> None:
    (tmp_path / "a.pdf").write_bytes(b"%PDF-1.7 fake")
    (tmp_path / "b.jpg").write_bytes(_jpeg(100, 80))
    blocks = file_blocks(sorted(tmp_path.iterdir()))
    assert [b["type"] for b in blocks] == ["document", "image"]
    assert blocks[0]["source"]["media_type"] == "application/pdf"


def test_unknown_file_type_is_refused(tmp_path: Path) -> None:
    (tmp_path / "x.exe").write_bytes(b"MZ")
    with pytest.raises(DraftError) as err:
        file_blocks([tmp_path / "x.exe"])
    assert err.value.code == "unsupported_file"


def test_photo_draft_end_to_end(tmp_path: Path) -> None:
    (tmp_path / "input").mkdir()
    (tmp_path / "input" / "1.jpg").write_bytes(_jpeg(200, 300))
    client = FakeClient(ANSWER)
    draft = extract(tmp_path, client=client, model="m")

    assert draft["title"] == "Omas Linsensuppe"
    assert draft["ingredients"] == ["200 g Linsen", "1 Zwiebel"]
    assert draft["prep_time_minutes"] == 10
    assert draft["total_time_minutes"] is None
    assert draft["uncertain"] == ["1 Zwiebel"]
    assert draft["source_kind"] == "photo"
    assert json.loads((tmp_path / "draft.json").read_text())["title"] == "Omas Linsensuppe"
    # Read twice, side by side; this answer says nothing about handwriting, so nobody is sure.
    assert len(client.requests) == 2
    assert draft["sure"] is False
    request = next(r for r in client.requests if "transcribe recipes" in r["system"])
    assert request["output_config"]["format"]["type"] == "json_schema"
    assert [b["type"] for b in request["messages"][0]["content"]] == ["image", "text"]


def test_social_caption_goes_into_prompt(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://www.tiktok.com/@koch/video/1")
    post = SocialPost("https://www.tiktok.com/@koch/video/1", "Linsensuppe! " * 10, "koch",
                      "https://p16.tiktokcdn.com/thumb.jpg")  # fmt: skip
    client = FakeClient(ANSWER)
    draft = extract(tmp_path, client=client, fetch_post=lambda _u: post)
    assert draft["source_kind"] == "social"
    assert draft["source_url"] == post.url
    assert draft["image_url"] == post.thumbnail_url
    text = client.requests[0]["messages"][0]["content"][-1]["text"]
    assert "Linsensuppe!" in text
    assert "by koch" in text


def test_short_caption_asks_for_text(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://www.tiktok.com/@koch/video/1")
    post = SocialPost("https://www.tiktok.com/@koch/video/1", "Rezept in den Kommentaren")
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=FakeClient(ANSWER), fetch_post=lambda _u: post)
    assert err.value.code == "no_caption"


def test_short_caption_with_pasted_text_works(tmp_path: Path) -> None:
    (tmp_path / "url.txt").write_text("https://www.instagram.com/p/abc/")
    (tmp_path / "text.txt").write_text("200 g Linsen, 1 Zwiebel …")
    post = SocialPost("https://www.instagram.com/p/abc/", "")
    draft = extract(tmp_path, client=FakeClient(ANSWER), fetch_post=lambda _u: post)
    assert draft["source_kind"] == "social"


def test_without_key_nothing_is_sent(tmp_path: Path) -> None:
    (tmp_path / "text.txt").write_text("Rezept")
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=None)
    assert err.value.code == "llm_off"


def test_not_a_recipe() -> None:
    with pytest.raises(DraftError) as err:
        to_draft({**ANSWER, "is_recipe": False}, "text", None)
    assert err.value.code == "not_recipe"


def test_draft_from_another_language_is_marked_translated() -> None:
    for german in (None, "de", "German"):
        answer = {**ANSWER, "source_language": german}
        assert to_draft(answer, "photo", None)["translated_from"] is None
    english = to_draft({**ANSWER, "source_language": "en-US"}, "photo", None)
    assert english["translated_from"] == "en"


def test_reading_asks_for_german_and_metric_measures(tmp_path: Path) -> None:
    (tmp_path / "text.txt").write_text("1 cup mushrooms")
    client = FakeClient(ANSWER)
    extract(tmp_path, client=client, model="m")
    request = client.requests[0]
    assert "Write in German" in request["system"]
    assert "Cups of solid food become grams" in request["system"]
    assert "source_language" in request["output_config"]["format"]["schema"]["required"]


def test_refusal_or_cut_answer_fails(tmp_path: Path) -> None:
    (tmp_path / "text.txt").write_text("Rezept")
    with pytest.raises(DraftError) as err:
        extract(tmp_path, client=FakeClient(ANSWER, stop_reason="refusal"))
    assert err.value.code == "llm_failed"


def test_cli_prints_error_code(tmp_path: Path, capsys: pytest.CaptureFixture[str],
                               monkeypatch: pytest.MonkeyPatch) -> None:  # fmt: skip
    monkeypatch.delenv("ANTHROPIC_API_KEY", raising=False)
    (tmp_path / "text.txt").write_text("Rezept")
    assert main(["--dir", str(tmp_path)]) == 1
    assert "Error-Code: llm_off" in capsys.readouterr().out


# --- social_caption -------------------------------------------------------------------


def test_tiktok_caption_from_title() -> None:
    seen: list[str] = []

    def fetch(url: str) -> dict[str, Any]:
        seen.append(url)
        return {
            "title": " Pasta ohne Sahne ",
            "author_name": "koch",
            "thumbnail_url": "https://t/x",
        }

    post = fetch_social_post("https://www.tiktok.com/@koch/video/1", fetch_json=fetch)
    assert post.caption == "Pasta ohne Sahne"
    assert post.author == "koch"
    assert seen[0].startswith("https://www.tiktok.com/oembed?url=https%3A%2F%2F")


def test_instagram_caption_from_embed_html() -> None:
    markup = (
        '<blockquote class="instagram-media"><div><p>Linsensuppe<br>200 g Linsen&amp;mehr</p>'
        '<p><a href="x">A post shared by Koch (@koch)</a></p></div></blockquote>'
        "<script async src='//www.instagram.com/embed.js'></script>"
    )
    post = fetch_social_post(
        "https://www.instagram.com/p/abc/", fetch_json=lambda _u: {"html": markup}
    )
    assert post.caption == "Linsensuppe\n200 g Linsen&mehr"


def test_social_rejects_other_hosts() -> None:
    with pytest.raises(ValueError, match="Instagram or TikTok"):
        fetch_social_post("https://example.com/p/1", fetch_json=lambda _u: {})


def test_html_to_text_drops_scripts() -> None:
    assert html_to_text("<p>A</p><script>x()</script><p>B</p>") == "A\nB"


def test_html_to_text_drops_scripts_with_unusual_end_tags() -> None:
    assert html_to_text("<p>A</p><SCRIPT>x()</script ><p>B</p>") == "A\nB"
    assert html_to_text("<p>A</p><script>x()</script\n bar><p>B</p>") == "A\nB"
    assert html_to_text("<p>A</p><style>p{}</style><p>B</p>") == "A\nB"


def test_html_to_text_keeps_breaks_and_entities() -> None:
    assert html_to_text("Erdbeer&shy;kuchen &amp; Rahm<br/>200 g Mehl<br>  1 Ei") == (
        "Erdbeer\u00adkuchen & Rahm\n200 g Mehl\n1 Ei"
    )


# --- import_draft ---------------------------------------------------------------------


DRAFT = {
    "title": "Omas Linsensuppe",
    "ingredients": ["200 g Linsen", "1 Zwiebel"],
    "instructions": ["Kochen."],
    "prep_time_minutes": 10,
    "source_kind": "photo",
    "source_url": "",
    "image_url": None,
}


def test_ids() -> None:
    assert draft_recipe_id(DRAFT, "3f2a9c1e-77aa-4b1c") == "eigen-3f2a9c1e77aa4b1c"
    social = {**DRAFT, "source_kind": "social", "source_url": "https://www.tiktok.com/@a/video/1"}
    assert draft_recipe_id(social, "x").startswith("social-")
    assert draft_recipe_id({**DRAFT, "id": "chefkoch-1"}, "x") == "chefkoch-1"
    with pytest.raises(ValueError, match="Invalid recipe id"):
        draft_recipe_id({**DRAFT, "id": "../etc"}, "x")


def _row(db: str, rid: str) -> tuple[Any, ...]:
    conn = sqlite3.connect(db)
    try:
        return tuple(
            conn.execute(
                "SELECT title, source_url, origin, image_path, prep_time_minutes FROM recipes"
                " WHERE id = ?",
                (rid,),
            ).fetchone()
        )
    finally:
        conn.close()


def test_import_draft_stores_row_with_origin(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    out = import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc123",
                       score_fn=_score, role_classifier=_NoRoles())  # fmt: skip
    assert out["id"] == "eigen-abc123"
    assert _row(db, "eigen-abc123") == ("Omas Linsensuppe", "manual", "photo", None, 10)


def test_own_recipe_from_blank_draft_is_stored(tmp_path: Path) -> None:
    # Shape the web app writes for "Write your own recipe" (DraftStore.CreateBlank) once
    # the person filled it in: no source_url key, an extra "blank" flag.
    own = {"title": "Omas Hafersuppe", "ingredients": ["50 g Haferflocken"],
           "instructions": ["Kochen."], "source_kind": "text", "blank": True}  # fmt: skip
    db = str(tmp_path / "r.db")
    out = import_draft(own, db_path=db, ingested_at=NOW, draft_name="f00d", score_fn=_score,
                       role_classifier=_NoRoles(), translate=False)  # fmt: skip
    assert out["id"] == "eigen-f00d"
    assert _row(db, "eigen-f00d") == ("Omas Hafersuppe", "manual", "text", None, None)


def test_own_recipe_restored_from_the_export_keeps_its_id(tmp_path: Path) -> None:
    # Shape the web app writes for an own recipe from the export ZIP (DraftStore.CreateRestored):
    # the old id, origin "text", so favourites and notes from recipe-extras.json still match.
    restored = {
        "id": "eigen-1a2b",
        "title": "Omas Hafersuppe",
        "ingredients": ["50 g Haferflocken"],
        "instructions": ["Kochen."],
        "prep_time_minutes": 5,
        "servings": 2,
        "source_kind": "text",
        "source_url": None,
    }
    db = str(tmp_path / "r.db")
    out = import_draft(restored, db_path=db, ingested_at=NOW, draft_name="9f9f", score_fn=_score,
                       role_classifier=_NoRoles(), translate=False)  # fmt: skip
    assert out["id"] == "eigen-1a2b"
    assert _row(db, "eigen-1a2b") == ("Omas Hafersuppe", "manual", "text", None, 5)


def test_scorer_gets_the_servings_for_the_dose_per_serving(tmp_path: Path) -> None:
    seen: list[dict[str, Any]] = []

    def score(recipe: dict[str, Any]) -> dict[str, Any]:
        seen.append(recipe)
        return _score(recipe)

    import_draft({**DRAFT, "servings": "4 Portionen"}, db_path=str(tmp_path / "r.db"),
                 ingested_at=NOW, draft_name="abc", score_fn=score, role_classifier=_NoRoles(),
                 translate=False)  # fmt: skip
    assert seen[0]["servings"] == 4


def test_edit_keeps_image(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft({**DRAFT, "image_url": "https://img.example.com/a.jpg"}, db_path=db,
                 ingested_at=NOW, draft_name="abc", score_fn=_score, role_classifier=_NoRoles(),
                 image_fetch_fn=lambda _u: b"jpg")  # fmt: skip
    edited = {**DRAFT, "id": "eigen-abc", "title": "Linsensuppe", "source_kind": "edited"}
    import_draft(edited, db_path=db, ingested_at=NOW, draft_name="x", score_fn=_score,
                 role_classifier=_NoRoles())  # fmt: skip
    title, _url, origin, image, _prep = _row(db, "eigen-abc")
    assert (title, origin) == ("Linsensuppe", "edited")
    assert image == "/recipe-images/eigen-abc.jpg"


def test_empty_draft_is_refused(tmp_path: Path) -> None:
    with pytest.raises(ValueError, match="title"):
        import_draft({**DRAFT, "ingredients": [" "]}, db_path=str(tmp_path / "r.db"),
                     ingested_at=NOW, draft_name="a", score_fn=_score)  # fmt: skip


def test_refresh_all_rerates_drafts_without_fetching(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles())  # fmt: skip
    assert [d["id"] for _u, d in stored_drafts(db)] == ["eigen-abc"]

    def no_scrape(url: str) -> dict[str, Any]:
        raise AssertionError(f"must not fetch {url}")

    results = refresh_all(db_path=db, now_fn=lambda: NOW, scrape_fn=no_scrape, score_fn=_score,
                          delay_fn=lambda _s: None)  # fmt: skip
    assert [(r["status"], r.get("id")) for r in results] == [("ok", "eigen-abc")]
    assert _row(db, "eigen-abc")[0] == "Omas Linsensuppe"


def test_stored_drafts_include_generated_recipes(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    generated = {**DRAFT, "source_kind": "generated"}
    import_draft(generated, db_path=db, ingested_at=NOW, draft_name="gen", score_fn=_score,
                 role_classifier=_NoRoles())  # fmt: skip
    stored = [(d["id"], d["source_kind"]) for _u, d in stored_drafts(db)]
    assert stored == [("eigen-gen", "generated")]


def test_refresh_all_skips_recipes_in_the_trash(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    import_draft(DRAFT, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=_score,
                 role_classifier=_NoRoles())  # fmt: skip
    (tmp_path / "recipe-extras.json").write_text(
        '[{"recipeId": "eigen-abc", "deletedAt": "2026-12-07T10:00:00Z"}]', encoding="utf-8"
    )
    assert stored_drafts(db) == []
    results = refresh_all(db_path=db, now_fn=lambda: NOW, score_fn=_score,
                          delay_fn=lambda _s: None)  # fmt: skip
    assert results == []


class _CountingTranslator:
    """Stands in for the Claude translator; records which recipes it saw."""

    def __init__(self) -> None:
        self.titles: list[str] = []

    def translate(self, source: Any, languages: Any) -> dict[str, Any]:
        self.titles.append(source.title)
        return {}


def test_import_draft_translates_like_a_link_import(tmp_path: Path) -> None:
    translator = _CountingTranslator()
    import_draft(
        DRAFT,
        db_path=str(tmp_path / "r.db"),
        ingested_at=NOW,
        draft_name="abc",
        score_fn=_score,
        role_classifier=_NoRoles(),
        translator=translator,
    )  # type: ignore[arg-type]
    assert translator.titles == [DRAFT["title"]]


def test_import_draft_can_leave_translation_to_refresh_all(tmp_path: Path) -> None:
    translator = _CountingTranslator()
    import_draft(
        DRAFT,
        db_path=str(tmp_path / "r.db"),
        ingested_at=NOW,
        draft_name="abc",
        score_fn=_score,
        role_classifier=_NoRoles(),
        translator=translator,
        translate=False,
    )  # type: ignore[arg-type]
    assert translator.titles == []


# --- generate_draft ----------------------------------------------------------

GENERATED = {"is_recipe": True, "title": "Reis-Pfanne mit Zucchini",
             "ingredients": ["200 g Reis", "1 Zucchini", "1 EL Rapsöl"],
             "instructions": ["Reis kochen.", "Zucchini anbraten, mischen."],
             "prep_time_minutes": 10, "cook_time_minutes": 20, "total_time_minutes": 30,
             "servings": None, "uncertain": []}  # fmt: skip


def _generate_request(tmp_path: Path, request: dict[str, Any]) -> Path:
    (tmp_path / "generate.json").write_text(json.dumps(request), encoding="utf-8")
    return tmp_path


def test_generated_draft_from_leftovers(tmp_path: Path) -> None:
    folder = _generate_request(tmp_path, {"words": ["Reis", "Zucchini"],
                                          "avoid": ["histamine", "trait:Gluten", "diet:Vegan"],
                                          "servings": 3})  # fmt: skip
    client = FakeClient(GENERATED)
    draft = extract(folder, client=client, model="m")
    assert draft["source_kind"] == "generated"
    assert draft["servings"] == 3  # the asked portions when the answer gives none
    assert draft["source_url"] == ""
    stored = json.loads((folder / "draft.json").read_text(encoding="utf-8"))
    assert stored["title"] == "Reis-Pfanne mit Zucchini"
    request = client.requests[0]
    prompt = request["messages"][0]["content"][0]["text"]
    assert "Reis, Zucchini" in prompt
    assert "low-histamine" in prompt and "no gluten" in prompt and "vegan diet" in prompt
    assert "Servings: 3." in prompt
    assert "household that manages food" in request["system"]


def test_generate_request_drops_unknown_keys_and_needs_words(tmp_path: Path) -> None:
    from daolicious_ingest.generate_draft import GenerateError, read_request  # noqa: PLC0415

    request = {"words": [" Reis ", ""], "avoid": ["trait:Gluten", "Anna", "x:y"], "servings": True}
    path = _generate_request(tmp_path, request) / "generate.json"
    assert read_request(path) == {"words": ["Reis"], "avoid": ["trait:Gluten"], "servings": 2}
    path.write_text(json.dumps({"words": [], "avoid": []}), encoding="utf-8")
    with pytest.raises(GenerateError):
        read_request(path)


def test_fodmap_traits_get_plain_names_in_the_prompt() -> None:
    from daolicious_ingest.generate_draft import restriction  # noqa: PLC0415

    assert "galacto-oligosaccharides" in restriction("trait:Gos")
    assert "fructans" in restriction("trait:Fructans")
    assert restriction("trait:TreeNuts") == "no tree nuts"


def test_generate_without_key_or_words_fails_with_a_code(tmp_path: Path) -> None:
    folder = _generate_request(tmp_path, {"words": ["Reis"], "avoid": []})
    with pytest.raises(DraftError) as off:
        extract(folder, client=None)
    assert off.value.code == "llm_off"
    _generate_request(tmp_path, {"words": [], "avoid": []})
    with pytest.raises(DraftError) as empty:
        extract(folder, client=FakeClient(GENERATED))
    assert empty.value.code == "no_dish"


def test_no_dish_possible_is_not_a_recipe(tmp_path: Path) -> None:
    folder = _generate_request(tmp_path, {"words": ["Salz"], "avoid": []})
    with pytest.raises(DraftError) as err:
        extract(folder, client=FakeClient({**GENERATED, "is_recipe": False}))
    assert err.value.code == "no_dish"


def test_fixture_client_answers_without_a_request(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    from daolicious_ingest.extract_draft import default_client  # noqa: PLC0415

    fixture = tmp_path / "answer.json"
    fixture.write_text(json.dumps(GENERATED), encoding="utf-8")
    monkeypatch.setenv("DAOLICIOUS_LLM_FIXTURE", str(fixture))
    folder = _generate_request(tmp_path, {"words": ["Reis"], "avoid": []})
    draft = extract(folder, client=default_client(), model="m")
    assert draft["title"] == "Reis-Pfanne mit Zucchini"


def test_generated_draft_is_stored_with_its_origin(tmp_path: Path) -> None:
    db = str(tmp_path / "r.db")
    draft = {**DRAFT, "source_kind": "generated", "source_url": ""}
    out = import_draft(draft, db_path=db, ingested_at=NOW, draft_name="beef",
                       score_fn=_score, role_classifier=_NoRoles())  # fmt: skip
    assert out["origin"] == "generated"


def test_edit_keeps_the_portals_categories_for_the_scorer(tmp_path: Path) -> None:
    seen: list[dict[str, Any]] = []

    def score(recipe: dict[str, Any]) -> dict[str, Any]:
        seen.append(recipe)
        return _score(recipe)

    db = str(tmp_path / "r.db")
    first = {**DRAFT, "id": "eigen-abc", "source_categories": ["Geflügel"]}
    import_draft(first, db_path=db, ingested_at=NOW, draft_name="abc", score_fn=score,
                 role_classifier=_NoRoles(), translate=False)  # fmt: skip
    edited = {**DRAFT, "id": "eigen-abc", "source_kind": "edited"}
    import_draft(edited, db_path=db, ingested_at=NOW, draft_name="x", score_fn=score,
                 role_classifier=_NoRoles(), translate=False, keep_roles=True)  # fmt: skip
    assert [s["source_categories"] for s in seen] == [["Geflügel"], ["Geflügel"]]


def test_told_text_asks_for_care_with_misheard_words(tmp_path: Path) -> None:
    (tmp_path / "text.txt").write_text("Zwei Ruiblea", encoding="utf-8")
    written, told = FakeClient(ANSWER), FakeClient(ANSWER)

    extract(tmp_path, client=written, model="m")
    (tmp_path / "told.txt").write_text("0", encoding="utf-8")
    extract(tmp_path, client=told, model="m")

    assert "recipe was told aloud" not in str(written.requests)
    assert "recipe was told aloud" in str(told.requests)


def test_told_text_is_never_stored_unseen(tmp_path: Path) -> None:
    said = "Omas Linsensuppe\nFür 4 Personen\n\nZutaten:\n200 g Linsen\n1 Zwiebel\n\nZubereitung:\n1. Zwiebel andünsten.\n2. Linsen kochen."  # noqa: E501
    (tmp_path / "text.txt").write_text(said, encoding="utf-8")
    answer = {**ANSWER, "servings": 4, "uncertain": []}

    assert extract(tmp_path, client=FakeClient(answer), model="m")["sure"] is True
    (tmp_path / "told.txt").write_text("0", encoding="utf-8")
    assert extract(tmp_path, client=FakeClient(answer), model="m")["sure"] is False
