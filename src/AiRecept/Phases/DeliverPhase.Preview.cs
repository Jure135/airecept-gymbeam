using System.Globalization;
using System.Net;
using System.Text;
using AiRecept.Core;
using AiRecept.Models;
using AiRecept.Rendering;
using SkiaSharp;

namespace AiRecept.Phases;

/// <summary>
/// preview.html – an opening with all posts at a glance, then one full-width section per post: the post the way
/// Instagram shows it, with its reasoning next to it. One self-contained file, coloured by the brand kit.
/// </summary>
public sealed partial class DeliverPhase
{
    private static string H(string s) => WebUtility.HtmlEncode(s ?? "");

    private static string CaptionHtml(string caption, IEnumerable<string> tags)
    {
        var body = H(caption).Replace("\n", "<br>");
        var t = string.Join(" ", tags.Select(x => $"<span class=\"tag\">{H(x)}</span>"));
        return body + (t.Length > 0 ? "<br><br>" + t : "");
    }

    /// <summary>The first candidate with enough contrast on the background (the last one is the safe fallback).</summary>
    private static string Readable(string background, double ratio, params string[] candidates)
    {
        var bg = ImageOps.ParseColor(background, SKColors.White);
        return candidates.FirstOrDefault(c => ImageOps.ContrastRatio(ImageOps.ParseColor(c, SKColors.Gray), bg) >= ratio) ?? candidates[^1];
    }

    private static string PreviewHtml(Brief brief, ResearchResult r, BrandAnalysis a, ContentPlan plan, List<DeliveredPost> posts, RunContext ctx)
    {
        var k = r.BrandKit;
        var avatar = "";
        var mark = string.IsNullOrEmpty(k.FaviconPng) ? "" : ctx.Abs(k.FaviconPng);
        if (File.Exists(mark)) avatar = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(mark));
        var avatarImg = avatar.Length > 0 ? $"<img src=\"{avatar}\" alt=\"\">" : "";

        var sb = new StringBuilder();
        sb.Append($$"""
<!doctype html>
<html lang="hr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{{H(brief.BrandName)}} – tri objave (AI recept)</title>
<style>
:root{--brand:{{k.Primary}};--dark:{{k.Dark}};--on-dark:{{Readable(k.Dark, 4.5, k.Secondary, k.Primary, "#FFFFFF")}};--num:{{Readable("#F5F4F1", 3, k.Primary, k.Secondary, "#191817")}};--num-dark:{{Readable("#111110", 3, k.Primary, k.Secondary, "#F4F2EF")}}}
{{PreviewCss}}
</style>
</head>
<body id="vrh">
<nav class="bar" aria-label="Objave"><div class="wrap">
<a class="bar-brand" href="#vrh">{{avatarImg}}<b>{{H(brief.InstagramHandle)}}</b></a>
<div class="bar-links">{{string.Concat(posts.Select(p => $"<a href=\"#objava{p.Concept.Number}\">Objava {p.Concept.Number}</a>"))}}</div>
</div></nav>
<header class="hero"><div class="wrap">
<div class="hero-text">
<h1>{{H(brief.BrandName)}}<span class="sep"> · </span><span class="sub">@{{H(brief.InstagramHandle)}} – tri gotove objave</span></h1>
<p class="lead">{{H(plan.StrategyNote)}}</p>
<p class="fine">Demonstracija (nije objavljeno). Generirano receptom <b>AiRecept {{RunContext.ToolVersion}}</b> · run <code>{{H(ctx.RunId)}}</code> · {{DateTimeOffset.Now:dd. MM. yyyy.}}</p>
<div class="swatches">
""");
        foreach (var (hex, role) in new[] { (k.Primary, "primarna"), (k.Secondary, "sekundarna"), (k.Dark, "tamna"), (k.Light, "svijetla") }
                     .Concat(a.Palette.Where(p => p.Role == "seasonal").Select(p => (p.Hex, "sezonska"))))
            sb.Append($"<span class=\"sw\"><i style=\"background:{H(hex)}\"></i>{H(hex)} {H(role)}</span>");
        sb.Append($$"""
</div>
</div>
<div class="fan">
""");
        var fan = posts.Where(p => p.Media.Count > 0).Take(5).ToList();
        foreach (var (p, i) in fan.Select((p, i) => (p, i - (fan.Count - 1) / 2.0)))
            sb.Append($"<a href=\"#objava{p.Concept.Number}\" style=\"--i:{i.ToString(CultureInfo.InvariantCulture)};z-index:{fan.Count - (int)Math.Abs(2 * i)}\"><img src=\"{H(p.Cover ?? p.Media[0])}\" alt=\"\"><span>Objava {p.Concept.Number}</span></a>\n");
        sb.Append("</div>\n</div></header>\n<main class=\"wrap\">\n");

        foreach (var p in posts)
        {
            var c = p.Concept;
            var tall = SlideRenderer.IsVertical(c.Format);
            sb.Append($"<article class=\"post{(tall ? " tall" : "")}\" id=\"objava{c.Number}\">\n<div class=\"label\"><h2>OBJAVA <span>{c.Number}</span></h2><small>{H(PlanPhase.FormatHr(c.Format))} · {H(PlanPhase.GoalHr(c.Goal))}</small></div>\n<div class=\"cols\">\n");
            sb.Append($"<div class=\"ig\">\n<div class=\"ighead\">{avatarImg}<div><b>{H(brief.InstagramHandle)}</b><span>{H(brief.BrandName)} · demo</span></div></div>\n");
            sb.Append("<div class=\"media\">");
            if (p.Video is not null)
                sb.Append($"<video src=\"{H(p.Video)}\" poster=\"{H(p.Cover ?? "")}\" controls loop playsinline preload=\"metadata\"></video>");
            else
            {
                sb.Append($"<div class=\"track\" data-track{(p.Media.Count > 1 ? " tabindex=\"0\"" : "")}>");
                foreach (var m in p.Media) sb.Append($"<img src=\"{H(m)}\" alt=\"{H(p.Spec.AltText)}\" loading=\"lazy\">");
                sb.Append("</div>");
                if (p.Media.Count > 1)
                {
                    sb.Append("<button class=\"nav l\" data-prev disabled aria-label=\"prethodni\">‹</button><button class=\"nav r\" data-next aria-label=\"sljedeći\">›</button>");
                    sb.Append("<div class=\"dots\" data-dots>" + string.Concat(p.Media.Select((_, i) => i == 0 ? "<i class=\"on\"></i>" : "<i></i>")) + "</div>");
                }
            }
            sb.Append("</div>\n");
            sb.Append("""
<div class="actions"><svg viewBox="0 0 24 24"><path d="M12 21s-7.5-4.6-9.3-9.2C1.4 8.4 3.6 5 7 5c2 0 3.4 1.1 5 3 1.6-1.9 3-3 5-3 3.4 0 5.6 3.4 4.3 6.8C19.5 16.4 12 21 12 21z"/></svg><svg viewBox="0 0 24 24"><path d="M21 12a8.5 8.5 0 0 1-12.6 7.4L3 21l1.6-5.2A8.5 8.5 0 1 1 21 12z"/></svg><svg viewBox="0 0 24 24"><path d="M22 3 9.5 13.5M22 3l-7 18-4-8-8-4z"/></svg><svg class="save" viewBox="0 0 24 24"><path d="M6 3h12v18l-6-4.5L6 21z"/></svg></div>

""");
            sb.Append($"<div class=\"caption\"><b>{H(brief.InstagramHandle)}</b>{CaptionHtml(p.Spec.Caption, p.Spec.Hashtags)}</div>\n</div>\n");

            sb.Append("<div class=\"info\">\n<dl class=\"meta\">");
            sb.Append($"<div class=\"goal\"><dt>Cilj i metrika</dt><dd>{H(PlanPhase.GoalHr(c.Goal))} – {H(c.PrimaryMetric)}</dd></div>");
            sb.Append($"<div><dt>Koncept</dt><dd>{H(c.Concept)}</dd></div>");
            sb.Append($"<div><dt>Zašto odgovara brendu</dt><dd>{H(c.WhyItFitsBrand)}</dd></div>");
            if (p.Review?.Iterations.LastOrDefault() is { } last)
            {
                var s = last.Scores;
                var scores = new[] { ("Brend", s.BrandConsistency), ("čitljivost", s.Legibility), ("proizvod", s.ProductAccuracy), ("tekst", s.CopyQuality), ("cilj", s.GoalFit) };
                sb.Append($"<div><dt>Provjera</dt><dd><span class=\"scores\">{string.Join("<span class=\"sep\"> · </span>", scores.Select(x => $"<span class=\"score\">{x.Item1} <b>{x.Item2}/10</b></span>"))}</span><span class=\"sep\"> · </span>{H(p.Review.Approval)}</dd></div>");
            }
            if (Audio(p).Length > 0) sb.Append($"<div><dt>Zvuk</dt><dd>{H(Audio(p))} – {(p.OwnTrack ? "vlastita podloga" : "originalna instrumentalna podloga, rezovi na dobu")}</dd></div>");
            sb.Append("</dl>\n");
            sb.Append($"<div class=\"files\">Datoteke: <a href=\"{H(p.Folder)}/\">{H(p.Folder)}/</a><span class=\"sep\"> · </span><a href=\"{H(p.Folder)}/objava.md\">objava.md</a><span class=\"sep\"> · </span><a href=\"{H(p.Folder)}/opis_objave.txt\">opis_objave.txt</a></div>\n</div>\n</div>\n</article>\n");
        }

        sb.Append($"""
</main>
<footer><div class="wrap">Proizvodi, pakiranja i logo su službene slike brenda (komponirane, nikad generirane). Cijene i tvrdnje dolaze isključivo iz provjerenih izvora navedenih u izvori_i_cinjenice.md. Brojke reakcija namjerno nisu prikazane (demo).</div></footer>
<script>
{PreviewScript}
</script>
</body>
</html>
""");
        return sb.ToString();
    }

    private const string PreviewCss = """
:root{color-scheme:light dark;--bg:#f5f4f1;--card:#fff;--text:#191817;--soft:#45423e;--muted:#6f6b65;--line:#e1ded8;--chip:#ebe9e4;--shadow:0 1px 2px rgba(25,20,12,.05),0 22px 50px -26px rgba(25,20,12,.28);--gutter:clamp(16px,2vw,40px);--air:clamp(44px,5.4vw,80px)}
@media (prefers-color-scheme:dark){:root{--num:var(--num-dark);--bg:#111110;--card:#1a1a19;--text:#f4f2ef;--soft:#cbc7c1;--muted:#98938b;--line:#2d2c2a;--chip:#262523;--shadow:0 1px 2px rgba(0,0,0,.4),0 22px 50px -26px rgba(0,0,0,.8)}}
*{box-sizing:border-box}
html{scroll-behavior:smooth;-webkit-text-size-adjust:100%}
body{margin:0;background:var(--bg);color:var(--text);font:16px/1.55 Inter,"Segoe UI Variable Text","Segoe UI",system-ui,-apple-system,Roboto,Helvetica,Arial,sans-serif}
img,video{display:block;max-width:100%}
.wrap{width:min(1360px,100% - 2*var(--gutter));margin-inline:auto}
h1,h2{font-family:Inter,"Segoe UI Variable Display","Segoe UI",system-ui,-apple-system,Roboto,Helvetica,Arial,sans-serif}
.sep{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
:focus-visible{outline:3px solid var(--brand);outline-offset:3px;border-radius:6px}

/* bar */
.bar{position:sticky;top:0;z-index:20;background:var(--card);border-bottom:1px solid var(--line)}
.bar .wrap{display:flex;align-items:center;justify-content:space-between;gap:16px;min-height:60px}
.bar-brand{display:flex;align-items:center;gap:10px;color:inherit;text-decoration:none}
.bar-brand img{width:32px;height:32px;border-radius:50%}
.bar-links{display:flex;gap:4px;min-width:0;overflow-x:auto;scrollbar-width:none}.bar-links::-webkit-scrollbar{display:none}
.bar-links a{padding:8px 16px;border-radius:999px;color:var(--muted);font-size:14.5px;font-weight:600;text-decoration:none;white-space:nowrap}
.bar-links a:hover{background:var(--chip);color:var(--text)}
.bar-links a[aria-current]{background:var(--text);color:var(--card)}

/* opening */
.hero{position:relative;isolation:isolate;overflow:hidden;background:var(--dark);color:#fff}
.hero::before,.hero::after{content:"";position:absolute;z-index:-1;aspect-ratio:1;border-radius:50%;background:rgba(255,255,255,.035)}
.hero::before{width:clamp(420px,52vw,780px);right:-5vw;top:22%}
.hero::after{width:clamp(560px,68vw,1020px);right:-13vw;top:2%}
.hero .wrap{display:grid;grid-template-columns:minmax(0,1.08fr) minmax(0,1fr);align-items:center;gap:clamp(32px,6vw,96px);padding-block:clamp(36px,4.6vw,68px)}
.hero h1{margin:0 0 22px;font-size:clamp(36px,5.2vw,68px);font-weight:800;line-height:1;letter-spacing:-.032em;text-wrap:balance}
.hero h1 .sub{display:block;margin-top:16px;font-size:clamp(18px,1.75vw,23px);font-weight:600;line-height:1.3;letter-spacing:-.01em;color:var(--on-dark)}
.hero p{margin:0}
.hero-text{display:flex;flex-direction:column}
.hero .fine{order:1}
.hero .lead{max-width:62ch;color:rgba(255,255,255,.84);text-wrap:pretty}
.swatches{display:flex;flex-wrap:wrap;gap:8px;margin:26px 0 22px}
.sw{display:inline-flex;align-items:center;gap:8px;padding:5px 12px 5px 6px;border:1px solid rgba(255,255,255,.16);border-radius:999px;font-size:13px;color:rgba(255,255,255,.84)}
.sw i{width:20px;height:20px;border-radius:50%;box-shadow:inset 0 0 0 1px rgba(255,255,255,.28)}
.hero .fine{font-size:13.5px;color:rgba(255,255,255,.64)}
.hero code{font-family:ui-monospace,Consolas,monospace;font-size:.95em}
.fan{isolation:isolate;display:grid;grid-auto-flow:column;grid-auto-columns:minmax(0,1fr);align-items:center;padding:8px 22px 26px}
.fan a{position:relative;top:calc(max(var(--i),-1*var(--i))*20px);display:block;justify-self:center;width:min(114%,300px);rotate:calc(var(--i)*6deg);color:#191817;text-decoration:none;transition:translate .25s ease}
.fan a:hover{translate:0 -10px}
.fan img{width:100%;aspect-ratio:4/5;object-fit:cover;object-position:50% 35%;border:5px solid #fff;border-radius:22px;box-shadow:0 26px 60px -16px rgba(0,0,0,.6)}
.fan span{position:absolute;left:50%;bottom:-14px;translate:-50% 0;padding:5px 14px;border-radius:999px;background:#fff;box-shadow:0 6px 18px rgba(0,0,0,.25);font-size:13px;font-weight:700;line-height:1.4;white-space:nowrap}

/* one section per post */
.post{padding-top:var(--air);scroll-margin-top:calc(86px - var(--air))}
.label{display:flex;align-items:center;gap:16px;margin-bottom:22px}
.label h2{margin:0;font-size:clamp(26px,2.6vw,36px);font-weight:800;line-height:1.1;letter-spacing:-.02em;white-space:nowrap}
.label h2 span{color:var(--num)}
.label small{padding:5px 14px;border-radius:999px;background:var(--chip);color:var(--soft);font-size:14px;font-weight:600}
.cols{display:grid;grid-template-columns:minmax(0,1.86fr) minmax(0,1fr);gap:clamp(28px,3.2vw,48px);align-items:start}
.tall .cols{grid-template-columns:minmax(0,1.6fr) minmax(0,1fr)}

/* the post, as on Instagram */
.ig{display:grid;grid-template:"media head" auto "media caption" 1fr "media actions" auto/minmax(0,1.2fr) minmax(0,1fr);background:var(--card);border:1px solid var(--line);border-radius:22px;overflow:hidden;box-shadow:var(--shadow)}
.tall .ig{grid-template-columns:minmax(0,.9fr) minmax(0,1fr)}
.ighead{grid-area:head;display:flex;align-items:center;gap:12px;padding:14px 18px;border-bottom:1px solid var(--line)}
.ighead img{width:38px;height:38px;border-radius:50%;object-fit:cover;box-shadow:0 0 0 2px var(--card),0 0 0 4px var(--brand)}
.ighead b{display:block;font-size:15px;line-height:1.3}.ighead span{display:block;font-size:13px;line-height:1.3;color:var(--muted)}
.media{grid-area:media;position:relative;display:flex;flex-direction:column;justify-content:center;min-width:0;background:#0d0d0d;container-type:inline-size}
.track{display:flex;overflow-x:auto;scroll-snap-type:x mandatory;scrollbar-width:none}.track::-webkit-scrollbar{display:none}
.track img{flex:0 0 100%;width:100%;aspect-ratio:4/5;object-fit:cover;scroll-snap-align:start}
.tall .track img,.media video{width:100%;aspect-ratio:9/16;background:#000}
@supports (width:1cqw){.post:not(.tall) .track{flex:1 1 125cqw;min-height:125cqw;max-height:132.5cqw}.post:not(.tall) .track img{height:100%;aspect-ratio:auto}}
.track:focus-visible{outline-offset:-3px}
.nav{position:absolute;top:calc(50% - 15px);translate:0 -50%;display:grid;place-items:center;width:40px;height:40px;padding:0 0 3px;border:0;border-radius:50%;background:rgba(255,255,255,.92);box-shadow:0 4px 14px rgba(0,0,0,.22);color:#191817;font:400 26px/1 system-ui,sans-serif;cursor:pointer;transition:opacity .2s}
.nav:hover{background:#fff}.nav:disabled{opacity:0;pointer-events:none}
.nav.l{left:12px}.nav.r{right:12px}
.dots{display:flex;justify-content:center;gap:6px;padding:12px 0}
.dots i{width:7px;height:7px;border-radius:50%;background:rgba(255,255,255,.3);transition:background .2s}.dots i.on{background:var(--brand)}
.caption{grid-area:caption;padding:16px 18px;font-size:14px;line-height:1.5;overflow-wrap:anywhere;text-wrap:pretty}
.tall .caption{font-size:15.5px;line-height:1.56}
.caption b{margin-right:6px}.tag{color:#2f66c4}
.actions{grid-area:actions;display:flex;gap:16px;padding:13px 18px;border-top:1px solid var(--line)}
.actions svg{width:25px;height:25px;stroke:var(--text);fill:none;stroke-width:1.7;stroke-linejoin:round}.actions .save{margin-left:auto}
@media (prefers-color-scheme:dark){.tag{color:#8fb4f5}}

/* the reasoning next to it */
.info{display:flex;flex-direction:column}
.meta{margin:0}
.meta>div{padding:14px 0;border-top:1px solid var(--line)}
.meta>div:first-child{padding-top:0;border-top:0}
.meta dt{margin-bottom:5px;font-size:13.5px;font-weight:700;line-height:1.3;color:var(--muted)}
.meta dd{margin:0;font-size:14.5px;line-height:1.52;color:var(--soft);text-wrap:pretty}
.meta .goal dd{font-size:19px;font-weight:700;line-height:1.32;letter-spacing:-.012em;color:var(--text)}
.scores{display:flex;flex-wrap:wrap;gap:5px;margin:3px 0 8px}
.score{padding:3px 9px;border-radius:999px;background:var(--chip);font-size:13px;color:var(--soft);white-space:nowrap}.score b{color:var(--text)}
.files{display:flex;flex-wrap:wrap;align-items:center;gap:8px;padding-top:16px;border-top:1px solid var(--line);font-size:13.5px;color:var(--muted)}
.files a{padding:4px 12px;border:1px solid var(--line);border-radius:999px;background:var(--card);color:var(--text);font-weight:600;text-decoration:none}
.files a:hover{border-color:var(--brand)}

footer{margin-top:clamp(56px,7vw,104px);border-top:1px solid var(--line);color:var(--muted);font-size:14px}
footer .wrap{padding-block:28px 48px;text-wrap:pretty}

@media (min-width:1272px) and (min-height:820px){.ig{position:sticky;top:84px}}
@media (min-width:1272px) and (max-width:1399px){
:root{--gutter:20px}
.cols{grid-template-columns:minmax(0,1.82fr) minmax(0,1fr);gap:32px}
.tall .cols{grid-template-columns:minmax(0,1.4fr) minmax(0,1fr)}
.ig{grid-template-columns:minmax(0,1.1fr) minmax(0,1fr)}
.tall .ig{grid-template-columns:minmax(0,.96fr) minmax(0,1fr)}
.ighead{padding:12px 16px}
.caption{padding:14px 16px;font-size:13.5px;line-height:1.46}
.tall .caption{font-size:14.5px}
.actions{padding:11px 16px}
.meta>div{padding:11px 0}
.meta dd{font-size:14px;line-height:1.5}
.meta .goal dd{font-size:18px}
.scores{gap:4px}
.score{padding:2px 7px;font-size:12.5px}
}
@media (max-width:1271px){
.cols,.tall .cols{grid-template-columns:minmax(0,1fr)}
.ig{grid-template-columns:min(52%,500px) minmax(0,1fr)}
.tall .ig{grid-template-columns:min(36%,340px) minmax(0,1fr)}
.caption,.tall .caption{font-size:clamp(13.5px,1.4vw,16px)}
.meta{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));column-gap:clamp(24px,3.4vw,40px)}
.meta>.goal{grid-column:1/-1;padding-bottom:18px}
.meta>div:nth-child(2),.meta>div:nth-child(3){grid-row:2/span 2}
.meta>div:nth-child(4){grid-area:2/3}
.meta>div:nth-child(5){grid-area:3/3}
}
@media (max-width:860px){
.hero .wrap{grid-template-columns:minmax(0,1fr)}
.fan{width:min(520px,100%);margin-inline:auto}
.post{max-width:600px;margin-inline:auto}
.ig{grid-template:"head" auto "media" auto "actions" auto "caption" auto/minmax(0,1fr)}
.tall .ig{grid-template:"media head" auto "media caption" 1fr "media actions" auto/min(47%,300px) minmax(0,1fr)}
.actions{padding:13px 18px 4px;border-top:0}
.tall .actions{padding:13px 18px;border-top:1px solid var(--line)}
.caption,.tall .caption{font-size:14.5px;line-height:1.5}
.caption{padding:8px 18px 20px}
.tall .caption{padding:16px 18px}
.meta{display:block}
}
@media (max-width:640px){
.bar-brand b{display:none}
.bar .wrap{min-height:56px}
.bar-links a{padding:8px 12px;font-size:14px}
.label{flex-wrap:wrap;gap:8px 14px;margin-bottom:16px}
.ig{border-radius:18px}
.tall .ig{grid-template:"head" auto "media" auto "actions" auto "caption" auto/minmax(0,1fr);width:min(440px,100%);margin-inline:auto}
.ighead{padding:12px 16px}
.actions,.tall .actions{padding:12px 16px 4px;border-top:0}
.caption,.tall .caption{padding:8px 16px 18px}
.meta .goal dd{font-size:18px}
.fan{padding-inline:10px}
.fan img{border-width:4px;border-radius:16px}
.fan span{padding:3px 11px;font-size:12px}
}
@media (prefers-reduced-motion:reduce){html{scroll-behavior:auto}*{transition:none!important}}
@media print{.bar,.nav{display:none}.post{break-inside:avoid}}
""";

    private const string PreviewScript = """
document.querySelectorAll('.post').forEach(function(post){
  var track=post.querySelector('[data-track]'); if(!track) return;
  var dots=post.querySelectorAll('[data-dots] i'), p=post.querySelector('[data-prev]'), n=post.querySelector('[data-next]'), last=track.children.length-1, target=0, settle;
  function at(){ return track.clientWidth ? Math.round(track.scrollLeft/track.clientWidth) : 0; }
  function go(d){ target=Math.max(0,Math.min(last,target+d)); track.scrollTo({left:target*track.clientWidth,behavior:'smooth'}); }
  function paint(){
    var i=at(); dots.forEach(function(d,j){d.classList.toggle('on',i===j)}); if(p) p.disabled=i<=0; if(n) n.disabled=i>=last;
  }
  function sync(){ target=at(); }
  if(p) p.addEventListener('click',function(){go(-1)}); if(n) n.addEventListener('click',function(){go(1)});
  track.addEventListener('keydown',function(e){ if(e.key==='ArrowRight'||e.key==='ArrowLeft'){ e.preventDefault(); go(e.key==='ArrowRight'?1:-1); } });
  track.addEventListener('scroll',paint,{passive:true}); window.addEventListener('resize',function(){paint();sync()}); paint();
  if('onscrollend' in window) track.addEventListener('scrollend',sync);
  else track.addEventListener('scroll',function(){clearTimeout(settle);settle=setTimeout(sync,200)},{passive:true});
});
(function(){
  var links=[].slice.call(document.querySelectorAll('.bar-links a')), posts=[].slice.call(document.querySelectorAll('.post')), queued=false;
  function mark(){
    queued=false; var y=window.innerHeight*.4, now='';
    posts.forEach(function(p){ var r=p.getBoundingClientRect(); if(r.top<=y&&r.bottom>y) now='#'+p.id; });
    links.forEach(function(a){ if(a.hash===now) a.setAttribute('aria-current','true'); else a.removeAttribute('aria-current'); });
  }
  function queue(){ if(!queued){ queued=true; requestAnimationFrame(mark); } }
  window.addEventListener('scroll',queue,{passive:true}); window.addEventListener('resize',queue); mark();
})();
""";
}
