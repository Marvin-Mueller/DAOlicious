"""Tests for state_behind.py: how a food is kept, behind the comma of a line with more words."""

import pytest

from daolicious_ingest.parse_ingredients import parse_ingredient


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln und Forelle, geräuchert", "kartoffeln und räucherforelle"),
        ("kartoffeln und forelle, geräuchert", "kartoffeln und räucherforelle"),
        ("Kartoffeln mit Forelle, geräuchert", "kartoffeln mit räucherforelle"),
        ("Zucchini und Lachs, kalt geräuchert, in Scheiben", "zucchini und räucherlachs"),
        ("Kartoffeln und Lachs, gebeizt", "kartoffeln und gebeizter lachs"),
        ("Reis und Kabeljau, gesalzen", "reis und gesalzener kabeljau"),
        ("Reis und Kabeljau, getrocknet", "reis und getrockneter kabeljau"),
        ("Kartoffeln und Rindfleisch, getrocknet", "kartoffeln und getrocknetes rindfleisch"),
        # The food need not stand right in front of the comma, nor the state right behind it.
        ("Wilder Lachs, geräuchert", "wilder räucherlachs"),
        ("Forelle mit Kopf, geräuchert", "räucherforelle mit kopf"),
        ("Lachs mit Haut, gesalzen", "gesalzener lachs"),
        ("Lachs aus Norwegen, geräuchert", "räucherlachs aus norwegen"),
        ("Lachs mit Dill, gebeizt", "gebeizter lachs mit dill"),
        ("Forelle und Kartoffeln, geräuchert", "räucherforelle und kartoffeln"),
        ("Forelle und Lachs, geräuchert", "räucherforelle und räucherlachs"),
        ("200 g wilder Lachs (Bio), geräuchert", "wilder räucherlachs"),
        ("Forelle, ohne Haut, geräuchert", "räucherforelle"),
        ("Lachs, in Stücken, geräuchert", "räucherlachs"),
        ("Forelle, am besten geräuchert", "räucherforelle"),
        ("Forelle, möglichst geräuchert", "räucherforelle"),
        ("Forelle, über Buchenholz geräuchert", "räucherforelle"),
    ],
)
def test_the_state_goes_to_the_food_it_is_said_of(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name


@pytest.mark.parametrize(
    ("line", "name"),
    [
        ("Kartoffeln und Forelle, nicht geräuchert", "kartoffeln und forelle"),
        ("Kartoffeln und Forelle, gewürfelt", "kartoffeln und forelle"),
        ("Veganer Lachs, geräuchert", "veganer lachs"),
        ("Zucchini ohne Lachs, geräuchert", "zucchini ohne lachs"),
        ("Sauce für Lachs, geräuchert", "sauce für lachs"),
        # Seasoning is no curing, and salt or drying is said of the last food alone.
        ("Nudeln mit Lachs, gesalzen und gepfeffert", "nudeln mit lachs"),
        ("Lachs mit gebratenem Spargel, gesalzen", "lachs mit gebratenem spargel"),
        ("Lachs mit Tomaten, getrocknet", "lachs mit getrocknete tomaten"),
        # The state belongs to the food behind the comma.
        ("Wilder Lachs, geräucherte Forelle", "wilder lachs und geräucherte forelle"),
        ("Forelle, Tofu, geräuchert", "forelle und tofu"),
        # Choices and pickled vegetables are read by rules of their own.
        ("Kartoffeln oder Forelle, geräuchert", "kartoffeln oder räucherforelle"),
        ("Kartoffeln und Gurken, eingelegt", "kartoffel und eingelegte gurken"),
    ],
)
def test_the_state_stays_away_from_other_foods(line: str, name: str) -> None:
    assert parse_ingredient(line).name == name
