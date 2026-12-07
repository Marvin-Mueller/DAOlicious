"""daolicious_ingest — Python ingest pipeline for DAOlicious.

Modules
-------
sighi_extract   Load and validate the cached SIGHI ingredient list.
scrape_chefkoch Scrape a Chefkoch recipe URL into a normalised dict.
parse_ingredients Parse a German ingredient line into (amount, unit, name).
structural_role Heuristically assign a structural role to each ingredient.
"""
