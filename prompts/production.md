TASK – Phase 4: write the final production spec for **post {{post_number}}** (format: `{{format}}`) from the content plan.

You write the copy that will actually be published plus the art direction. Code renders your spec with the brand kit (official logo, colours, font) and the official product images – you choose templates, backgrounds and asset IDs.

Template catalogue (only these templates exist):

{{template_catalog}}

Image generation: {{image_capabilities}}

Copy rules:

- Brief language (Croatian by default) in the brand voice from the analysis – respect the form of address. Short and punchy; respect the copy limits in the catalogue (longer text gets shrunk or cut).
- Every number, price, nutrition value or property must appear literally in a fact you list in `fact_ids_used`. If you derive a number (e.g. price per serving), declare it in `calculations` with an arithmetic expression that uses only numbers from the facts. Never round or change prices.
- If you mention a price, add the date from the fact (e.g. "Cijena na gymbeam.hr 29. 11. 2026.") in the footnote or caption.
- No health claims beyond the facts, no superlatives without a fact, no invented quotes or testimonials.
- Headline highlight: wrap 1–3 key words in `**double asterisks**`.
- No emojis inside slide texts (they do not render reliably); emojis are welcome in the caption, as the brand uses them.
- Caption: hook in the first line (max {{hook_chars}} characters), then value, then CTA; line breaks like the brand; NO hashtags inside the caption.
- `hashtags`: at most {{max_hashtags}}, include the brand hashtags from the analysis.
- `alt_text`: describe what is visible on the first slide/scene.

Design rules:

- Slide 1 must stop the scroll (cover or product_hero). For carousels and reels the last slide/scene carries the CTA (cta template).
- Vary templates within a carousel but keep one background family so the post reads as one series (e.g. brand_solid for hook/CTA + light or dark for content).
- Choose asset IDs by looking at the attached contact sheet: use images that show the current packaging of exactly the product/variant the copy talks about. White-background packshots are cut out automatically; images with coloured backgrounds are shown on a white card – prefer clean packshots for hero slides.
- For grid/split items set `asset_id` per item.
- Reels: 3–6 scenes, `duration_seconds` 2.5–4 each, one idea per scene, very little text per scene, the last scene is the CTA.
- `design_rationale`: 2–3 sentences.
