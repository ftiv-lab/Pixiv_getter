"""Pixiv OAuth PKCE トークン取得スクリプト（全自動版）.

使い方:
  python get_token.py

動作:
  1. 専用のChromeウィンドウを起動（既存Chromeとは別プロファイル）
  2. Pixivログイン画面を表示
  3. ユーザーがログインすると、Chrome DevTools Protocol経由で
     callbackのcodeを自動キャプチャ
  4. refresh_tokenを取得し、keyringに自動保存

参考: https://gist.github.com/ZipFile/c9ebedb224406f4f11845ab700124362
"""
from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
from base64 import urlsafe_b64encode
from hashlib import sha256
from pathlib import Path
from secrets import token_urlsafe
from urllib.parse import urlencode

import requests
import websocket

USER_AGENT = "PixivAndroidApp/5.0.234 (Android 11; Pixel 5)"
REDIRECT_URI = "https://app-api.pixiv.net/web/v1/users/auth/pixiv/callback"
LOGIN_URL = "https://app-api.pixiv.net/web/v1/login"
AUTH_TOKEN_URL = "https://oauth.secure.pixiv.net/auth/token"
CLIENT_ID = "MOBrBDS8blbauoSck0ZfDbtuzpyT"
CLIENT_SECRET = "lsACyCD94FhDUtGTXi3QzcFE2uU1hqtDaKeqrdwj"

CDP_PORT = 9515
CALLBACK_MARKER = "/callback"
CODE_PARAM = "code="


def _s256(data: bytes) -> str:
    return urlsafe_b64encode(sha256(data).digest()).rstrip(b"=").decode("ascii")


def _oauth_pkce() -> tuple[str, str]:
    code_verifier = token_urlsafe(32)
    code_challenge = _s256(code_verifier.encode("ascii"))
    return code_verifier, code_challenge


def _extract_code(url: str) -> str | None:
    """URLからPixiv OAuth codeを抽出."""
    if CALLBACK_MARKER not in url or CODE_PARAM not in url:
        return None
    try:
        code = url.split(CODE_PARAM)[1].split("&")[0].strip()
        return code if code else None
    except (IndexError, ValueError):
        return None


def _find_chrome() -> str | None:
    """Chrome実行ファイルのパスを検索."""
    candidates = [
        os.path.expandvars(r"%ProgramFiles%\Google\Chrome\Application\chrome.exe"),
        os.path.expandvars(r"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe"),
        os.path.expandvars(r"%LocalAppData%\Google\Chrome\Application\chrome.exe"),
    ]
    for path in candidates:
        if os.path.isfile(path):
            return path
    # PATH上にあるか確認
    which = shutil.which("chrome") or shutil.which("google-chrome")
    return which


def _launch_chrome(url: str, port: int, user_data_dir: str) -> subprocess.Popen:
    """CDPデバッグポート付きでChromeを起動."""
    chrome = _find_chrome()
    if not chrome:
        raise FileNotFoundError(
            "Chromeが見つかりません。Google Chromeをインストールしてください。"
        )

    args = [
        chrome,
        f"--remote-debugging-port={port}",
        f"--remote-allow-origins=*",
        f"--user-data-dir={user_data_dir}",
        "--no-first-run",
        "--no-default-browser-check",
        url,
    ]
    return subprocess.Popen(
        args,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )


def _wait_for_cdp(port: int, timeout: float = 15.0) -> str:
    """CDPエンドポイントが準備できるまで待機し、WebSocket URLを返す."""
    deadline = time.time() + timeout
    while time.time() < deadline:
        try:
            resp = requests.get(f"http://127.0.0.1:{port}/json", timeout=2)
            tabs = resp.json()
            for tab in tabs:
                if tab.get("type") == "page":
                    return tab["webSocketDebuggerUrl"]
        except Exception:
            pass
        time.sleep(0.5)
    raise TimeoutError("Chrome CDPへの接続がタイムアウトしました。")


def _monitor_network(ws_url: str, timeout: float = 180.0) -> str | None:
    """CDPでネットワークを監視し、callback URLからcodeを取得."""
    ws = websocket.create_connection(ws_url, timeout=10)

    # Network domain を有効化
    ws.send(json.dumps({"id": 1, "method": "Network.enable"}))
    ws.recv()  # response to Network.enable

    ws.settimeout(2.0)
    deadline = time.time() + timeout

    while time.time() < deadline:
        try:
            msg = ws.recv()
            data = json.loads(msg)

            # リクエストURLを監視
            method = data.get("method", "")
            if method in ("Network.requestWillBeSent", "Network.responseReceived"):
                params = data.get("params", {})

                # requestWillBeSent の場合
                request_url = params.get("request", {}).get("url", "")
                code = _extract_code(request_url)
                if code:
                    ws.close()
                    return code

                # responseReceived の場合
                response_url = params.get("response", {}).get("url", "")
                code = _extract_code(response_url)
                if code:
                    ws.close()
                    return code

                # redirectResponse の場合
                redirect_url = params.get("redirectResponse", {}).get("url", "")
                code = _extract_code(redirect_url)
                if code:
                    ws.close()
                    return code

                # documentURL も確認
                doc_url = params.get("documentURL", "")
                code = _extract_code(doc_url)
                if code:
                    ws.close()
                    return code

        except websocket.WebSocketTimeoutException:
            continue
        except Exception:
            break

    ws.close()
    return None


def _exchange_code(code: str, code_verifier: str) -> dict:
    """authorization code を refresh_token に交換."""
    response = requests.post(
        AUTH_TOKEN_URL,
        data={
            "client_id": CLIENT_ID,
            "client_secret": CLIENT_SECRET,
            "code": code,
            "code_verifier": code_verifier,
            "grant_type": "authorization_code",
            "include_policy": "true",
            "redirect_uri": REDIRECT_URI,
        },
        headers={"User-Agent": USER_AGENT},
    )
    return response.json()


def login() -> None:
    code_verifier, code_challenge = _oauth_pkce()

    login_params = {
        "code_challenge": code_challenge,
        "code_challenge_method": "S256",
        "client": "pixiv-android",
    }
    login_url = f"{LOGIN_URL}?{urlencode(login_params)}"

    print("=" * 50)
    print("  Pixiv Getter - トークン取得（自動版）")
    print("=" * 50)
    print()

    # 一時プロファイルでChromeを起動
    tmp_dir = tempfile.mkdtemp(prefix="pixiv_getter_chrome_")
    chrome_proc = None

    try:
        print("Chromeを起動中...")
        chrome_proc = _launch_chrome(login_url, CDP_PORT, tmp_dir)

        print("CDP接続を待機中...")
        ws_url = _wait_for_cdp(CDP_PORT)
        print("CDP接続成功")
        print()
        print("  Chromeウィンドウでpixivにログインしてください。")
        print("  ログインが完了すると自動で検出します。")
        print("  （3分間待機します）")
        print()

        code = _monitor_network(ws_url, timeout=180.0)

        if not code:
            print("タイムアウト: codeを検出できませんでした。")
            print("もう一度 python get_token.py を実行してください。")
            return

        print(f"code を自動検出しました: {code[:8]}...")
        print("refresh_token を取得中...")
        print()

        data = _exchange_code(code, code_verifier)
        if "refresh_token" not in data:
            print("エラー: トークン取得に失敗しました。")
            if "error" in data:
                print(f"  {data.get('error', '')}: {data.get('message', data.get('error_description', ''))}")
            return

        refresh_token = data["refresh_token"]

        # keyring に自動保存
        saved = False
        try:
            import keyring
            keyring.set_password("pixiv_getter", "refresh_token", refresh_token)
            saved = True
        except Exception as e:
            print(f"keyring保存に失敗: {e}")

        print("=" * 50)
        print("  取得成功！")
        print(f"  refresh_token: {refresh_token[:8]}...{refresh_token[-8:]}")
        if saved:
            print("  keyring に自動保存しました")
        else:
            print(f"  refresh_token: {refresh_token}")
            print("  手動で登録してください:")
            print("    python -m pixiv_getter --setup")
        print("=" * 50)
        print()
        if saved:
            print("すぐに使えます:")
            print("  python -m pixiv_getter --mode bookmarks --dry-run")

    except FileNotFoundError as e:
        print(f"エラー: {e}")
    except TimeoutError as e:
        print(f"エラー: {e}")
    except Exception as e:
        print(f"予期しないエラー: {e}")
    finally:
        # Chromeを終了
        if chrome_proc:
            try:
                chrome_proc.terminate()
                chrome_proc.wait(timeout=5)
            except Exception:
                pass
        # 一時プロファイルを削除
        try:
            shutil.rmtree(tmp_dir, ignore_errors=True)
        except Exception:
            pass


if __name__ == "__main__":
    login()
