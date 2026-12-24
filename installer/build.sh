#!/bin/bash
# يبني SmartMerge-Setup.exe. يحتاج إلى: nsis وpython3-markdown
set -e
cd "$(dirname "$0")"
python3 - <<'PY'
import markdown, re
md = open("../README.md", encoding="utf-8").read()
md = re.sub(r"<!-- web -->.*?<!-- /web -->", "", md, flags=re.S)   # أقسام لصفحة GitHub فقط: التنصيب والصور والتطوير
md = re.sub(r"</?div[^>]*>|\[(?:`)?([^\]`]+)(?:`)?\]\((?!http)[^)]*\)", r"\1", md)   # الروابط النسبية لا تعمل في الدليل المثبَّت
body = markdown.markdown(md, extensions=["tables", "sane_lists"])
open("Guide.html", "w", encoding="utf-8").write("""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>دليل الدمج الذكي</title>
<style>body{font:16px/1.8 "Segoe UI",Tahoma,sans-serif;color:#1f2933;max-width:760px;margin:40px auto;padding:0 20px}h1{font-size:28px;color:#0b6e4f}h2{font-size:20px;margin-top:36px}
table{border-collapse:collapse;width:100%}td,th{border:1px solid #d5dbe1;padding:8px 12px;text-align:start;vertical-align:top}th{background:#e4f2ec}code{background:#f2f4f6;padding:1px 5px;border-radius:4px;direction:ltr;unicode-bidi:embed}hr{border:0;border-top:1px solid #d5dbe1;margin:32px 0}</style></head><body>""" + body + "</body></html>")
PY
makensis -V2 -INPUTCHARSET UTF8 "$@" SmartMerge.nsi
