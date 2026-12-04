"""Contrato de tendências com fixtures locais: sem acesso à rede ou credenciais."""
from __future__ import annotations

import importlib.util
from pathlib import Path
from unittest import TestCase, main
from unittest.mock import patch
from io import BytesIO
import sys
import tempfile

BRIDGE = Path(__file__).resolve().parents[1] / "trends_bridge.py"
spec = importlib.util.spec_from_file_location("trends_bridge", BRIDGE)
bridge = importlib.util.module_from_spec(spec)
assert spec.loader is not None
spec.loader.exec_module(bridge)


class TrendBridgeTests(TestCase):
    def test_google_rss_br(self):
        rss = b"""<rss><channel><item><title>Luminaria LED</title>
            <link>https://trends.google.com/trending?geo=BR</link>
            <pubDate>Fri, 04 Dec 2026 10:00:00 GMT</pubDate>
            </item><item><title>Abajur</title><link>http://evil.invalid</link>
            </item></channel></rss>"""
        rows = bridge.parse_google_rss(rss)
        self.assertEqual(len(rows), 2)
        self.assertEqual(rows[0]["keyword"], "Luminaria LED")
        self.assertEqual(rows[0]["source"], "google_rss")
        self.assertEqual(rows[0]["rank"], 1)
        self.assertTrue(rows[0]["published_utc"].endswith("+00:00"))
        self.assertEqual(rows[1]["search_url"], "")

    def test_meli_groups_never_invent_volume(self):
        data = [{"keyword": "Produto " + str(i), "url":
                 "https://lista.mercadolivre.com.br/produto"} for i in range(50)]
        rows = bridge.parse_meli_trends(data)
        self.assertEqual(len(rows), 50)
        self.assertEqual(rows[0]["group"], "Maior crescimento")
        self.assertEqual(rows[10]["group"], "Mais desejadas")
        self.assertEqual(rows[30]["group"], "Mais populares")
        self.assertFalse(any("sales" in x or "volume" in x for x in rows))

    def test_meli_rejects_foreign_urls(self):
        rows = bridge.parse_meli_trends([
            {"keyword": "notebook gamer", "url": "https://lista.mercadolibre.cl/notebook"},
            {"keyword": "abajur", "url": "https://lista.mercadolivre.com.br/abajur"},
        ])
        self.assertEqual(rows[0]["search_url"], "")
        self.assertIn("mercadolivre.com.br", rows[1]["search_url"])

    def test_meli_token_is_only_for_official_api(self):
        with tempfile.TemporaryDirectory() as tmp:
            automation = Path(tmp) / "automation"
            automation.mkdir()
            (automation / "ml_discovery.py").write_text(
                "def read_token(): return 'SECRET_TOKEN'\n"
                "def _api_get(path,params=None,token=None):\n"
                "    assert token=='SECRET_TOKEN'\n"
                "    assert path=='/trends/MLB'\n"
                "    return [{'keyword':'luminaria RGB','url':'https://lista.mercadolivre.com.br/luminaria-rgb'}]\n",
                encoding="utf-8")
            try:
                response = bridge.collect_meli(Path(tmp), "")
                self.assertEqual(response["items"][0]["keyword"], "luminaria RGB")
                self.assertNotIn("SECRET_TOKEN", str(response))
            finally:
                sys.modules.pop("automation.ml_discovery", None)
                sys.modules.pop("automation", None)
                if tmp in sys.path:
                    sys.path.remove(tmp)

    def test_bad_category_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "automation"
            path.mkdir()
            (path / "ml_discovery.py").write_text("")
            with self.assertRaisesRegex(ValueError, "Categoria"):
                bridge.collect_meli(Path(tmp), "MLA123")


if __name__ == "__main__":
    main()
