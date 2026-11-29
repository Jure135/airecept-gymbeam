TASK – Phase 5, review round {{round}} for **post {{post_number}}**.

The attached images are the rendered slides of this post (in order), followed by the official product contact sheet. Below are the current spec and the results of deterministic checks done by code – treat those results as facts.

Current spec:

```json
{{spec_json}}
```

Deterministic checks:

{{checks}}

Act as a strict creative director and fact checker:

1. Look at every slide image and score 1–10: **brand_consistency** (colours, logo, typography, spirit), **legibility** (hierarchy, contrast, text size on a phone screen), **product_accuracy** (right product and current packaging, not distorted, matches the copy), **copy_quality** (Croatian grammar, diacritics, form of address, tone, clarity), **goal_fit** (does it drive the planned metric).
2. List concrete issues (severity blocker/major/minor) with a precise fix. Every deterministic issue with severity blocker or major MUST be fixed in your revision.
3. Return `revised_spec`: the complete corrected spec (same post_number and format). Shorten copy that overflows, remove or correct unverified numbers (exact fact values only), change background/template for contrast problems, swap assets that show the wrong product. Keep what works – do not rewrite for its own sake.
4. Set `spec_changed` truthfully and `approved: true` only if no blocker/major issue remains after your revision.

Template catalogue (reference):

{{template_catalog}}

Hashtag limit: {{max_hashtags}}.
