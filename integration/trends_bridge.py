"""Coleta de tendências brasileiras em fontes oficiais, sem scraping do Pinterest.

Saída: JSON compacto para o Studio. Nunca envia tokens OAuth ao WinForms.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import sys
from datetime import datetime, timezone
from email.utils import parsedate_to_datetime
from urllib.parse import urlsplit
from urllib.request import Request, urlopen
from xml.etree import ElementTree


GOOGLE_FEED = "https://trends.google.com/trending/rss?geo=BR"
ML_HOSTS = {"lista.mercadolivre.com.br", "www.mercadolivre.com.br",
            "mercadolivre.com.br"}


def emit(payload: dict) -> int:
    print(json.dumps(payload, ensure_ascii=False, separators=(",", ":")))
    return 0


def valid_search_link(value: object, source: str) -> str:
    if not isinstance(value, str) or len(value) > 2048:
        return ""
    try:
        url = urlsplit(value)
    except ValueError:
        return ""
    host = (url.hostname or "").lower()
    if url.scheme != "https" or url.username or url.password or url.port not in (None, 443):
        return ""
    if source == "mercadolivre":
        return value if host in ML_HOSTS else ""
    if source == "google":
        return value if host.endswith(".google.com") or host == "trends.google.com" else ""
    return ""


def parse_google_rss(data: bytes) -> list[dict]:
    if len(data) > 2_000_000:
        raise ValueError("Feed Google ultrapassou o limite de 2 MB.")
    root = ElementTree.fromstring(data)
    result = []
    for item in root.findall("./channel/item")[:50]:
        term = (item.findtext("title") or "").strip()
        if not (3 <= len(term) <= 180):
            continue
        link = valid_search_link(item.findtext("link"), "google")
        published = ""
        raw_date = (item.findtext("pubDate") or "").strip()
        try:
            if raw_date:
                published = parsedate_to_datetime(raw_date).astimezone(
                    timezone.utc).isoformat()
        except (ValueError, TypeError, OverflowError):
            pass
        result.append({
            "keyword": term, "source": "google_rss", "search_url": link,
            "group": "Em alta", "rank": len(result) + 1,
            "published_utc": published
        })
    return result


def collect_google() -> dict:
    request = Request(GOOGLE_FEED, headers={
        "User-Agent": "GarimpoDaVezStudio/1.0 (consulta RSS pública)",
        "Accept": "application/rss+xml, application/xml",
    })
    with urlopen(request, timeout=18) as response:
        if response.status != 200:
            raise ValueError("Google Trends RSS retornou HTTP " + str(response.status))
        data = response.read(2_000_001)
    rows = parse_google_rss(data)
    return {
        "ok": True, "origin": "google_rss_br", "items": rows,
        "warning": "" if rows else "Feed sem termos; confira o RSS no navegador."
    }


def parse_meli_trends(data: object) -> list[dict]:
    if not isinstance(data, list):
        raise ValueError("Resposta do recurso de tendências do Mercado Livre não é uma lista.")
    result = []
    for index, item in enumerate(data[:50]):
        if not isinstance(item, dict):
            continue
        keyword = item.get("keyword")
        if not isinstance(keyword, str) or not (3 <= len(keyword.strip()) <= 180):
            continue
        position = index + 1
        group = ("Maior crescimento" if position <= 10 else
                 "Mais desejadas" if position <= 30 else "Mais populares")
        result.append({
            "keyword": keyword.strip(), "source": "meli_trends",
            "search_url": valid_search_link(item.get("url"), "mercadolivre"),
            "group": group, "rank": position, "published_utc": ""
        })
    return result


def collect_meli(root: Path, category: str) -> dict:
    if not (root / "automation" / "ml_discovery.py").is_file():
        raise ValueError("Configure o caminho do repositório Python garimpo-da-vez.")
    if category and not re.fullmatch(r"MLB[0-9]{2,12}", category):
        raise ValueError("Categoria oficial do Mercado Livre inválida.")
    sys.path.insert(0, str(root))
    from automation.ml_discovery import read_token, _api_get
    token = read_token()  # OAuth original; nenhum token é impresso no JSON.
    path = "/trends/MLB" + ("/" + category if category else "")
    data = _api_get(path, token=token)
    return {
        "ok": True, "origin": "meli_trends_br",
        "items": parse_meli_trends(data),
        "warning": "Tendências semanais: classificação ordinal oficial; não são métricas de venda."
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--action", choices=["google", "meli"], required=True)
    parser.add_argument("--root", default="")
    parser.add_argument("--category", default="")
    args = parser.parse_args()
    if args.action == "meli":
        result = collect_meli(Path(args.root).expanduser().resolve(), args.category)
    else:
        result = collect_google()
    result["observed_utc"] = datetime.now(timezone.utc).isoformat()
    return emit(result)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        message = str(exc)
        if len(message) > 280:
            message = message[:280]
        emit({"ok": False, "error": message})
        sys.exit(1)
