# main.py  -- Set Snatcher (v1.4)
# 2025 - v1.4: mejoras: priorización YT Music, --dump-json, resolución única por canción,
# sanitización de nombres, config persistente (config.json), popup SC con recuerdo efímero,
# evitar duplicados por URL en la sesión, botón "Guardar configuración".
#
# Requisitos: Python 3.11+, customtkinter, assets/yt-dlp.exe y assets/ffmpeg/bin/ffmpeg.exe
# Compatible con PyInstaller (resource_path maneja sys._MEIPASS).
#
# Nota: este archivo parte del main.py original y aplica las actualizaciones solicitadas.

import os
import sys
import re
import json
import time
import threading
import queue
import shutil
import subprocess
# --- Forzar UTF-8 en subprocess.run (evita UnicodeDecodeError en Windows) ---
import subprocess as _subprocess

_run_original = _subprocess.run

def run_utf8(*args, **kwargs):
    # Si no especifican encoding, forzamos utf-8 y evitamos crasheos por caracteres raros
    kwargs.setdefault("encoding", "utf-8")
    kwargs.setdefault("errors", "ignore")
    return _run_original(*args, **kwargs)

# Reemplazamos subprocess.run globalmente
subprocess.run = run_utf8
# ---------------------------------------------------------------------------
import csv
from datetime import datetime
from pathlib import Path
from typing import Optional, List, Dict, Any, Tuple

# GUI
try:
    import customtkinter as ctk
    from tkinter import filedialog, messagebox
    from PIL import Image  # para iconos futuros (no usado aún)
except ImportError as exc:
    raise SystemExit(
        "Faltan dependencias de interfaz. Ejecuta scripts/setup.ps1 y vuelve a intentarlo."
    ) from exc

APP_NAME = "Set Snatcher"
VERSION = "1.4"

SUPPORTED_FORMATS = [
    "WAV",
    "AIFF",
    "FLAC",
    "MP3 (320kbps CBR)",
    "AAC/M4A",
]

LOSSLESS_EXTS = {"WAV": ".wav", "AIFF": ".aiff", "FLAC": ".flac"}
LOSSY_EXTS = {"MP3 (320kbps CBR)": ".mp3", "AAC/M4A": ".m4a"}

DEFAULT_OUTPUT_FORMAT = "WAV"

# ---------------------------------------------------------------------
# Resource helpers (for PyInstaller packaging)
# ---------------------------------------------------------------------
def resource_path(*parts: str) -> Path:
    """Return absolute path to a resource, working for dev and PyInstaller."""
    if getattr(sys, 'frozen', False):
        base_path = Path(sys._MEIPASS)  # type: ignore[attr-defined]
    else:
        base_path = Path(__file__).resolve().parents[2]
    return base_path.joinpath(*parts)


def app_data_path(*parts: str) -> Path:
    """Return a per-user writable path outside the source repository."""
    local_app_data = os.environ.get("LOCALAPPDATA")
    base_path = Path(local_app_data) if local_app_data else Path.home() / ".set-snatcher"
    app_directory = base_path / "SetSnatcher"
    app_directory.mkdir(parents=True, exist_ok=True)
    return app_directory.joinpath(*parts)

def detect_assets() -> dict:
    """Detect assets under assets/ folder. Returns dict with keys yt_dlp and ffmpeg."""
    yt = resource_path("assets", "yt-dlp.exe")
    ff = resource_path("assets", "ffmpeg", "bin", "ffmpeg.exe")
    return {
        "yt_dlp": yt if yt.exists() else None,
        "ffmpeg": ff if ff.exists() else None,
    }

ASSETS = detect_assets()

# ---------------------------------------------------------------------
# DJ filename optimization rules (mismos helpers que tenías, ampliados)
# ---------------------------------------------------------------------
ARTIST_SEP_WORDS = [
    r"\bft\.?\b",
    r"\bfeat\.?\b",
    r"\bfeaturing\b",
    r"\bcon\b",
    r"\bx\b",
    r"\bvs\.?\b",
    r"&",
]

SEP_PATTERN = re.compile("|".join(ARTIST_SEP_WORDS), flags=re.IGNORECASE)

def strip_leading_numbering(text: str) -> str:
    text = re.sub(r"^\s*\d+\s*[-_.)]*\s*", "", text)
    return text

def collect_modifiers(text: str) -> tuple[str, list[str]]:
    mods: list[str] = []

    def _bracket_repl(m: re.Match) -> str:
        content = m.group(1)
        if content:
            mods.append(content)
        return " "

    text = re.sub(r"\[(.*?)\]", _bracket_repl, text)

    def _paren_repl(m: re.Match) -> str:
        content = m.group(1)
        if content:
            mods.append(content)
        return " "

    text = re.sub(r"\((.*?)\)", _paren_repl, text)
    return text, mods

def normalize_spaces(text: str) -> str:
    text = re.sub(r"\s+", " ", text)
    text = text.strip()
    return text

def normalize_artists(raw: str) -> str:
    tmp = SEP_PATTERN.sub(",", f" {raw} ")
    parts = re.split(r",|/|\|", tmp)
    artists = []
    for p in parts:
        name = normalize_spaces(p)
        if not name:
            continue
        name = re.sub(r"^(ft\.?|feat\.?|featuring|vs\.?|x)\s+", "", name, flags=re.IGNORECASE)
        name = re.sub(r"\s+(ft\.?|feat\.?|featuring|vs\.?|x)$", "", name, flags=re.IGNORECASE)
        if name and name.upper() not in [a.upper() for a in artists]:
            artists.append(name)
    artists_up = [a.upper() for a in artists]
    return ", ".join(artists_up)

def optimize_filename(original: str) -> str:
    base = Path(original).stem
    base = base.replace("_", " ")
    base = strip_leading_numbering(base)
    base, mods = collect_modifiers(base)
    base = normalize_spaces(base)
    segments = [s.strip() for s in re.split(r"\s-\s", base) if s.strip()]
    artists = ""
    title = base
    if len(segments) >= 2:
        left, right = segments[0], segments[1]
        if len(segments) == 3:
            title = segments[1]
            artists = segments[2]
        else:
            artists = left
            title = right
    else:
        title = base
    artists_norm = normalize_artists(artists) if artists else ""
    title_norm = normalize_spaces(title).upper()
    mods_norm = []
    for m in mods:
        m = normalize_spaces(m)
        if not m:
            continue
        m = m.replace("[", "").replace("]", "")
        mods_norm.append(m)
    mods_join = normalize_spaces(" ".join(mods_norm)).upper()
    if artists_norm and title_norm:
        final_base = f"{artists_norm} - {title_norm}"
    else:
        final_base = title_norm or artists_norm or base.upper()
    if mods_join:
        final_base = f"{final_base} ({mods_join})"
    return final_base

# ---------------------------------------------------------------------
# Helpers de priorización / búsqueda
# ---------------------------------------------------------------------

EXTENDED_KEYWORDS = [
    "extended mix", "club mix", "12\" mix", "extended", "club edit", "club version", "club extended"
]
OFFICIAL_POSITIVE = [
    "official audio", "official video", "official", "studio", "topic"
]
AVOID_NEGATIVE = [
    "radio edit", "sped up", "nightcore", "8d", "live", "lyrics", "lyric video", "slowed", "tiktok", "shorts"
]

def _looks_like_url(s: str) -> bool:
    return bool(re.match(r"^https?://", s.strip(), flags=re.IGNORECASE))

def _extract_ytsearch_n(expr: str) -> Tuple[bool, int]:
    m = re.match(r"^\s*ytsearch(\d*):", expr.strip(), flags=re.IGNORECASE)
    if not m:
        return (False, 0)
    n = m.group(1)
    return (True, int(n) if n else 0)

def _has_any(text: str, terms: List[str]) -> bool:
    t = text.lower()
    return any(k in t for k in terms)

def _score_candidate(info: Dict[str, Any], mode: str) -> float:
    """Mayor score = mejor. Usa view_count, duration y keywords."""
    title = (info.get("title") or "")[:300].lower()
    view_count = info.get("view_count") or 0
    duration = info.get("duration") or 0  # segundos

    # penalizaciones globales
    score = 0.0
    if _has_any(title, AVOID_NEGATIVE):
        score -= 5_000

    # bonus por vistas (log-ish)
    score += (view_count ** 0.5)

    # bonus por duración razonable
    if duration:
        # extended mejor si >= 240s
        if duration >= 240:
            score += 200
        elif duration < 150:
            score -= 500

    # según modo
    if mode == "Extended":
        if _has_any(title, EXTENDED_KEYWORDS):
            score += 3_000
        if _has_any(title, ["remix"]):
            score += 200  # remixes a veces son útiles
        if _has_any(title, ["instrumental"]):
            score -= 200
    elif mode == "Official":
        if _has_any(title, OFFICIAL_POSITIVE):
            score += 2_000
        if _has_any(title, EXTENDED_KEYWORDS + ["remix", "club"]):
            score -= 800
    else:  # Ambas
        # Intento equilibrado
        if _has_any(title, EXTENDED_KEYWORDS):
            score += 1_500
        if _has_any(title, OFFICIAL_POSITIVE):
            score += 1_000

    return score

# ---------------------------------------------------------------------
# Utilities / Sanitización mejorada
# ---------------------------------------------------------------------
def _sanitize_name(name: str) -> str:
    """Sanitiza nombres para archivos/carpetas:
       __ -> -
       _ -> espacio
       elimina caracteres inválidos de Windows
       normaliza espacios"""
    if name is None:
        return ""
    # __ -> -
    name = name.replace("__", "-")
    # _ -> espacio
    name = name.replace("_", " ")
    # eliminar caracteres inválidos de Windows
    name = re.sub(r'[<>:"/\\|?*]', "", name)
    # trim / normalizar espacios
    name = normalize_spaces(name)
    return name

# Mantener compatibilidad: sanitize_folder_name ahora usa _sanitize_name
def sanitize_folder_name(name: str) -> str:
    return _sanitize_name(name)

# ---------------------------------------------------------------------
# Download / Conversion Worker (ahora con selección de mejores resultados)
# ---------------------------------------------------------------------

class DownloadWorker(threading.Thread):
    def __init__(self, app, tasks: list[str], dest_folder: Path, output_format: str,
                 keep_original_names: bool, cookies_path: Optional[Path],
                 log_path: Path, delay_seconds: int = 15, dj_rules: bool = True,
                 embed_metadata: bool = True, selection_mode: str = "Ambas") -> None:
        super().__init__(daemon=True)
        self.app = app
        self.tasks = tasks[:]  # shallow copy
        self.dest_folder = dest_folder
        self.output_format = output_format
        self.keep_original_names = keep_original_names
        self.cookies_path = cookies_path
        self.log_path = log_path
        self.errors = 0
        self.completed = 0
        self.total = 0
        self.stop_flag = False
        self._pause_event = threading.Event()
        self._pause_event.set()  # when clear -> paused; when set -> running
        self.delay_seconds = int(delay_seconds or 15)
        self.dj_rules = bool(dj_rules)
        self.embed_metadata = bool(embed_metadata)
        self.selection_mode = selection_mode  # "Extended" | "Official" | "Ambas"
        self._downloaded_urls: set[str] = set()  # trackear URLs ya descargadas en esta sesión

    # Control methods
    def pause(self) -> None:
        self._pause_event.clear()
        self.log("Pausa solicitada por el usuario.")

    def resume(self) -> None:
        self._pause_event.set()
        self.log("Reanudando descargas...")

    def stop(self) -> None:
        self.stop_flag = True
        self._pause_event.set()
        self.log("Cancelando descargas...")

    def is_paused(self) -> bool:
        return not self._pause_event.is_set()

    # Logging helper
    def log(self, text: str) -> None:
        ts = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        line = f"[{ts}] {text}\n"
        try:
            with open(self.log_path, "a", encoding="utf-8") as f:
                f.write(line)
        except Exception:
            pass
        self.app.append_log_ui(line)

    def run(self) -> None:
        self.total = self._count_total_items(self.tasks)
        self.app.set_progress(0, self.total)
        self.log(f"Iniciando sesión de descargas | Formato: {self.output_format} | Carpeta: {self.dest_folder}")
        self.log(f"Tasks: {json.dumps(self.tasks, ensure_ascii=False)}")
        idx = 0
        for url in self.tasks:
            if self.stop_flag:
                break

            # Wait if paused
            while not self._pause_event.is_set():
                if self.stop_flag:
                    break
                time.sleep(0.2)
            if self.stop_flag:
                break

            try:
                items = self._expand_url(url)
            except Exception as e:
                self.errors += 1
                self.log(f"ERROR expandiendo URL: {url} -> {e}")
                continue

            playlist_subfolder = None
            if len(items) > 1:
                playlist_subfolder = self._ask_playlist_folder(url)
                if playlist_subfolder is None:
                    self.log(f"Playlist cancelada por el usuario: {url}")
                    self.total -= len(items)
                    continue

            for item_url in items:
                if self.stop_flag:
                    break
                while not self._pause_event.is_set():
                    if self.stop_flag:
                        break
                    time.sleep(0.2)
                if self.stop_flag:
                    break

                idx += 1
                try:
                    # Resolver búsqueda si es ytsearchN>1
                    direct_url = self._maybe_resolve_search(item_url)

                    # Si ya descargamos esa URL en esta sesión, la ignoramos para evitar duplicados
                    if direct_url in self._downloaded_urls:
                        self.log(f"Omitiendo (ya descargado): {direct_url}")
                    else:
                        self._process_single(direct_url, playlist_subfolder, idx)
                        self._downloaded_urls.add(direct_url)
                        self.completed += 1
                except Exception as e:
                    self.errors += 1
                    self.log(f"ERROR procesando {item_url}: {e}")
                finally:
                    if idx < self.total and not self.stop_flag:
                        remaining = self.delay_seconds
                        self.log(f"Delay entre descargas: {remaining} segundos.")
                        while remaining > 0:
                            if self.stop_flag:
                                break
                            if not self._pause_event.is_set():
                                while not self._pause_event.is_set():
                                    if self.stop_flag:
                                        break
                                    time.sleep(0.2)
                            time.sleep(0.5)
                            remaining -= 0.5

        summary = f"{self.completed} descargas completadas, {self.errors} con error"
        self.log(summary)
        self.app.finish_with_message(self.log_path, self.completed, self.errors)

    # ------------------------------------------------------------------
    # Existing helpers adapted to embed metadata option and DJ rules toggle
    # ------------------------------------------------------------------
    def _ytdlp_base_cmd(self) -> list[str]:
        if not ASSETS.get("yt_dlp"):
            raise RuntimeError("No se encontró yt-dlp.exe en assets/.")
        cmd = [str(ASSETS["yt_dlp"])]
        # Si existe ffmpeg en assets, lo pasamos a yt-dlp explícitamente
        if ASSETS.get("ffmpeg"):
            cmd += ["--ffmpeg-location", str(Path(ASSETS["ffmpeg"]).parent)]
        return cmd

    def _ffmpeg_path(self) -> Path:
        if not ASSETS.get("ffmpeg"):
            raise RuntimeError("No se encontró ffmpeg.exe en assets/ffmpeg/bin/.")
        return ASSETS["ffmpeg"]

    def _expand_url(self, url: str) -> list[str]:
        """Return list of URLs. If playlist, return each item URL; else [url]."""
        # Si es una expresión ytsearch*, tratar como único item (resolveremos más adelante)
        is_search, _ = _extract_ytsearch_n(url)
        if is_search:
            return [url]
        try:
            cmd = self._ytdlp_base_cmd() + [
                "--flat-playlist",
                "--ignore-errors",
                "--print", "%(webpage_url)s",
                url,
            ]
            if self.cookies_path and self.cookies_path.exists():
                cmd += ["--cookies", str(self.cookies_path)]
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
            lines = [ln.strip() for ln in proc.stdout.splitlines() if ln.strip()]
            if len(lines) > 1:
                return lines
        except Exception:
            pass
        return [url]

    def _ask_playlist_folder(self, url: str) -> Optional[Path]:
        """Ask user for subfolder naming (modal). Now supports ephemeral session 'remember choice' for SoundCloud playlists."""
        playlist_title = self._get_playlist_title(url) or "PLAYLIST"
        playlist_title = _sanitize_name(playlist_title)

        # Si ya definimos durante la sesión cómo proceder con playlists SC, aplicar sin preguntar
        sc_choice = getattr(self, "_sc_session_choice", None)  # None = no definido, True = usar nombre SC, False = manual
        # Detectar si la URL es SoundCloud (simple heuristic)
        is_sc = "soundcloud.com" in (url or "").lower()

        # Si ya tenemos elección de sesión para SC y esto es SC -> aplicar automáticamente
        if is_sc and sc_choice is not None:
            if sc_choice:
                sub = self.dest_folder / playlist_title
                sub.mkdir(parents=True, exist_ok=True)
                return sub
            else:
                # Forzar ingreso manual (pedir nombre)
                name = self._prompt_for_folder_name(playlist_title)
                if name is None:
                    return None
                sub = self.dest_folder / _sanitize_name(name)
                sub.mkdir(parents=True, exist_ok=True)
                return sub

        # Si no es SC o no hay elección en sesión -> mostrar modal con checkbox "recordar elección durante la sesión"
        q: queue.Queue = queue.Queue()

        def show_modal():
            win = ctk.CTkToplevel(self.app)
            win.title("Opciones de playlist")
            win.geometry("520x260")
            win.grab_set()
            label = ctk.CTkLabel(win, text="Detectada playlist. ¿Cómo quieres nombrar la subcarpeta?")
            label.pack(pady=8)
            entry_var = ctk.StringVar(value=playlist_title)
            entry = ctk.CTkEntry(win, textvariable=entry_var, width=460)
            entry.pack(pady=6)

            use_sc_var = ctk.BooleanVar(value=True)  # opción por defecto: usar nombre de playlist
            remember_var = ctk.BooleanVar(value=False)  # recordar solo durante la sesión

            chk_sc = ctk.CTkCheckBox(win, text="Usar nombre de la playlist de SoundCloud", variable=use_sc_var)
            chk_sc.pack(pady=(6,2))
            chk_rem = ctk.CTkCheckBox(win, text="Recordar elección durante esta sesión (solo hasta cerrar la app)", variable=remember_var)
            chk_rem.pack(pady=(2,8))

            def accept():
                name = entry_var.get().strip()
                # Si user seleccionó usar nombre SC, usaremos playlist_title; si no, usaremos el campo entry
                choice = {
                    "use_sc": bool(use_sc_var.get()),
                    "remember": bool(remember_var.get()),
                    "name": name
                }
                q.put(choice)
                win.destroy()

            def cancel():
                q.put(None)
                win.destroy()

            actions = ctk.CTkFrame(win)
            actions.pack(pady=10)
            ok_btn = ctk.CTkButton(actions, text="Aceptar", command=accept)
            ok_btn.grid(row=0, column=0, padx=6)
            cancel_btn = ctk.CTkButton(actions, text="Cancelar", fg_color="#444", hover_color="#555", command=cancel)
            cancel_btn.grid(row=0, column=1, padx=6)

        self.app.safe_call(show_modal)
        result = q.get()
        if result is None:
            return None

        # Si marcaron recordar, guardamos la elección en memoria de sesión (no en config.json)
        if result.get("remember"):
            self._sc_session_choice = bool(result.get("use_sc"))

        # Construir subfolder según elección
        if result.get("use_sc"):
            subname = playlist_title
        else:
            subname = result.get("name") or playlist_title

        sub = self.dest_folder / _sanitize_name(subname)
        sub.mkdir(parents=True, exist_ok=True)
        return sub

    def _prompt_for_folder_name(self, default: str) -> Optional[str]:
        """Modal muy simple para pedir nombre manual cuando la sesión forzó manual."""
        q: queue.Queue = queue.Queue()
        def show_input():
            win = ctk.CTkToplevel(self.app)
            win.title("Nombre de subcarpeta")
            win.geometry("460x160")
            win.grab_set()
            label = ctk.CTkLabel(win, text="Ingresa nombre para la subcarpeta de la playlist:")
            label.pack(pady=8)
            entry_var = ctk.StringVar(value=default)
            entry = ctk.CTkEntry(win, textvariable=entry_var, width=420)
            entry.pack(pady=6)
            def accept():
                val = entry_var.get().strip()
                if not val:
                    messagebox.showwarning(APP_NAME, "Ingresa un nombre válido.")
                    return
                q.put(val)
                win.destroy()
            def cancel():
                q.put(None)
                win.destroy()
            btns = ctk.CTkFrame(win)
            btns.pack(pady=8)
            ctk.CTkButton(btns, text="Aceptar", command=accept).grid(row=0, column=0, padx=6)
            ctk.CTkButton(btns, text="Cancelar", command=cancel).grid(row=0, column=1, padx=6)
        self.app.safe_call(show_input)
        return q.get()

    def _maybe_resolve_search(self, expr: str) -> str:
        """Si expr es ytsearchN, resolver los candidatos y devolver 1 webpage_url (mejor)."""
        is_search, n = _extract_ytsearch_n(expr)
        if not is_search:
            return expr
        # si es ytsearch1, dejar que yt-dlp lo resuelva directo
        if n and n <= 1:
            return expr

        # Asegurar que consultamos hasta 15
        expr_norm = re.sub(r"^ytsearch\d*:", "ytsearch15:", expr, flags=re.IGNORECASE)

        # Primero intentar con el filtro original (p. ej. site:music.youtube.com si venía así)
        cmd = self._ytdlp_base_cmd() + [
            "--dump-json",
            "--ignore-errors",
            "--flat-playlist",
            expr_norm,
        ]
        if self.cookies_path and self.cookies_path.exists():
            cmd += ["--cookies", str(self.cookies_path)]

        self.log(f"Resolviendo candidatos (primer intento): {expr_norm}")
        proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
        lines = [ln for ln in (proc.stdout or "").splitlines() if ln.strip()]

        # Si no hay candidatos y la query contenía site:music.youtube.com -> intentar sin ese filtro (fallback)
        if not lines and "site:music.youtube.com" in expr_norm.lower():
            expr_fallback = re.sub(r"\s*site:music\.youtube\.com", "", expr_norm, flags=re.IGNORECASE)
            self.log(f"No se encontraron candidatos en YT Music; reintentando sin filter: {expr_fallback}")
            cmd = self._ytdlp_base_cmd() + [
                "--dump-json",
                "--ignore-errors",
                "--flat-playlist",
                expr_fallback,
            ]
            if self.cookies_path and self.cookies_path.exists():
                cmd += ["--cookies", str(self.cookies_path)]
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False)
            lines = [ln for ln in (proc.stdout or "").splitlines() if ln.strip()]

        if not lines:
            self.log("No se encontraron candidatos en ninguna búsqueda; devolviendo la expresión sin resolver.")
            return expr

        infos: List[Dict[str, Any]] = []
        for ln in lines:
            try:
                data = json.loads(ln)
            except Exception:
                continue
            # dump-json da keys más completas; intentar extraer url/webpage_url
            url = data.get("webpage_url") or data.get("url") or data.get("original_url")
            infos.append({
                "title": data.get("title"),
                "duration": data.get("duration"),
                "view_count": data.get("view_count") or 0,
                "webpage_url": url,
                "uploader": data.get("uploader"),
                "extractor": data.get("extractor"),
            })

        infos = [i for i in infos if i.get("webpage_url")]
        if not infos:
            self.log("No candidatos con webpage_url válidos; devolviendo la expresión original.")
            return expr

        # Ordenamiento: preferir resultados provenientes de music.youtube.com (si están presentes)
        def prefers_music(i):
            return "music.youtube.com" in (i.get("webpage_url") or "") or (i.get("extractor") and "music" in (i.get("extractor") or ""))

        # Primero separar candidatos de YT Music y luego el resto
        music_candidates = [i for i in infos if prefers_music(i)]
        other_candidates = [i for i in infos if i not in music_candidates]
        ordered_candidates = music_candidates + other_candidates

        # Puntuar y elegir el mejor
        chosen = max(ordered_candidates, key=lambda x: _score_candidate(x, self.selection_mode))
        url = chosen.get("webpage_url")
        title = chosen.get("title") or "(sin título)"
        self.log(f"Mejor candidato elegido: {title} | {url}")
        return url

    def _process_single(self, url: str, playlist_subfolder: Optional[Path], index: int) -> None:
        target_dir = playlist_subfolder or self.dest_folder
        target_dir.mkdir(parents=True, exist_ok=True)
        output_tmpl = str(target_dir / "%(title)s.%(ext)s")

        # --- yt-dlp command ---
        cmd = self._ytdlp_base_cmd() + [
            "-f", "bestaudio/best",
            "--no-overwrites",
            "--no-continue",
            "--restrict-filenames",   # <<< agregado
            "--newline",
            "--no-progress",
            "--no-playlist",
            "-o", output_tmpl,
            url,
        ]
        if self.cookies_path and self.cookies_path.exists():
            cmd += ["--cookies", str(self.cookies_path)]
        if self.embed_metadata:
            cmd += ["--add-metadata"]

        self.log(f"Descargando: {url}")
        result = subprocess.run(cmd, capture_output=True, text=True, cwd=target_dir)

        if result.returncode != 0:
            # Log completo del error
            full_err = (result.stderr or "").strip() or "Error desconocido"
            self.log("yt-dlp error completo:\n" + full_err)
            raise RuntimeError(f"yt-dlp fallo: {full_err.splitlines()[-1]}")

        downloaded = self._find_newest_media(target_dir)
        if not downloaded:
            raise RuntimeError("No se encontró el archivo descargado.")

        out_path = self._convert_if_needed(downloaded)
        final_path = self._apply_filename_rules(out_path)

        if self.embed_metadata:
            try:
                info = self._probe_info_with_ytdlp(url, target_dir)
                if info:
                    self._apply_metadata_ffmpeg(final_path, info)
            except Exception as e:
                self.log(f"Advertencia metadata: {e}")

        self.log(f"OK: {final_path.name}")
        self.app.increment_progress(index, self.total)

    def _probe_info_with_ytdlp(self, url: str, cwd: Path) -> dict:
        try:
            cmd = self._ytdlp_base_cmd() + ["--print-json", "--no-warnings", "--skip-download", url]
            if self.cookies_path and self.cookies_path.exists():
                cmd += ["--cookies", str(self.cookies_path)]
            proc = subprocess.run(cmd, capture_output=True, text=True, check=False, cwd=cwd)
            out = proc.stdout.strip()
            if not out:
                return {}
            line = out.splitlines()[0]
            info = json.loads(line)
            return {
                "title": info.get("title"),
                "artist": info.get("artist") or (info.get("uploader") or None),
                "album": info.get("album"),
                "date": info.get("release_date") or info.get("upload_date"),
            }
        except Exception:
            return {}

    def _apply_metadata_ffmpeg(self, path: Path, metadata: dict) -> None:
        ffmpeg = self._ffmpeg_path()
        tags = []
        if metadata.get("title"):
            tags += ["-metadata", f"title={metadata['title']}"]
        if metadata.get("artist"):
            tags += ["-metadata", f"artist={metadata['artist']}"]
        if metadata.get("album"):
            tags += ["-metadata", f"album={metadata['album']}"]
        if metadata.get("date"):
            tags += ["-metadata", f"date={metadata['date']}"]
        if not tags:
            return
        tmp = path.with_suffix(path.suffix + ".tmp")
        args = [str(ffmpeg), "-y", "-i", str(path)] + tags + ["-c", "copy", str(tmp)]
        proc = subprocess.run(args, capture_output=True, text=True)
        if proc.returncode == 0 and tmp.exists():
            try:
                path.unlink(missing_ok=True)
            except Exception:
                pass
            tmp.rename(path)

    def _find_newest_media(self, folder: Path) -> Optional[Path]:
        media_exts = {".webm", ".m4a", ".mp3", ".wav", ".flac", ".aac", ".opus", ".ogg", ".aiff", ".wma"}
        candidates = [p for p in folder.glob("*") if p.suffix.lower() in media_exts and p.is_file()]
        if not candidates:
            return None
        candidates.sort(key=lambda p: p.stat().st_mtime, reverse=True)
        return candidates[0]

    def _convert_if_needed(self, src: Path) -> Path:
        desired = self.output_format
        if desired in LOSSLESS_EXTS:
            ext = LOSSLESS_EXTS[desired]
        else:
            ext = LOSSY_EXTS[desired]
        if src.suffix.lower() == ext:
            return src
        dest = src.with_suffix(ext)
        ffmpeg = self._ffmpeg_path()
        if desired == "WAV":
            args = [str(ffmpeg), "-y", "-i", str(src), "-c:a", "pcm_s16le", str(dest)]
        elif desired == "AIFF":
            args = [str(ffmpeg), "-y", "-i", str(src), "-c:a", "pcm_s16be", str(dest)]
        elif desired == "FLAC":
            args = [str(ffmpeg), "-y", "-i", str(src), "-c:a", "flac", "-compression_level", "5", str(dest)]
        elif desired == "MP3 (320kbps CBR)":
            args = [str(ffmpeg), "-y", "-i", str(src), "-c:a", "libmp3lame", "-b:a", "320k", str(dest)]
        elif desired == "AAC/M4A":
            args = [str(ffmpeg), "-y", "-i", str(src), "-c:a", "aac", "-b:a", "256k", str(dest)]
        else:
            raise RuntimeError("Formato no soportado")
        conv = subprocess.run(args, capture_output=True, text=True)
        if conv.returncode != 0:
            raise RuntimeError(f"ffmpeg fallo: {(conv.stderr or '').splitlines()[-1] if conv.stderr else 'desconocido'}")
        try:
            src.unlink(missing_ok=True)
        except Exception:
            pass
        return dest

    def _apply_filename_rules(self, src: Path) -> Path:
        if self.keep_original_names:
            return src
        if not self.dj_rules:
            new_name_base = src.stem.upper()
            new_name = Path(new_name_base).with_suffix(src.suffix).name
        else:
            new_name_base = optimize_filename(src.name)
            new_name = Path(new_name_base).with_suffix(src.suffix).name
        dest = src.with_name(new_name)
        if dest.exists() and dest.resolve() != src.resolve():
            base = dest.stem
            ext = dest.suffix
            k = 1
            while True:
                candidate = src.with_name(f"{base} ({k}){ext}")
                if not candidate.exists():
                    dest = candidate
                    break
                k += 1
        try:
            src.rename(dest)
        except Exception:
            shutil.copy2(src, dest)
            try:
                src.unlink(missing_ok=True)
            except Exception:
                pass
        return dest

    def _count_total_items(self, urls: list[str]) -> int:
        # No expandir búsquedas como múltiples items; cuentan como 1
        total = 0
        for u in urls:
            try:
                is_search, _ = _extract_ytsearch_n(u)
                if is_search:
                    total += 1
                else:
                    items = self._expand_url(u)
                    total += max(1, len(items))
            except Exception:
                total += 1
        return total

# ---------------------------------------------------------------------
# GUI Application (SetSnatcherApp)
# ---------------------------------------------------------------------
class SetSnatcherApp(ctk.CTk):
    def __init__(self) -> None:
        super().__init__()
        try:
            ctk.set_appearance_mode("dark")
            ctk.set_default_color_theme("blue")
        except Exception:
            pass
        self.title(f"{APP_NAME} – v{VERSION}")
        self.geometry("1024x680")
        self.minsize(900, 580)

        # State variables
        self.output_format_var = ctk.StringVar(value=DEFAULT_OUTPUT_FORMAT)
        self.keep_original_var = ctk.BooleanVar(value=False)
        self.dj_rules_var = ctk.BooleanVar(value=True)  # New: modify using rules DJ
        self.cookies_path_var = ctk.StringVar(value="")
        music_folder = Path.home() / "Music"
        self.dest_folder_var = ctk.StringVar(value=str(music_folder if music_folder.exists() else Path.home()))
        self.delay_var = ctk.IntVar(value=15)  # New delay spinner
        self.embed_metadata_var = ctk.BooleanVar(value=True)  # option to embed metadata when possible

        # v1.4 – nuevas preferencias
        self.search_source_var = ctk.StringVar(value="YouTube Music")  # "YouTube" | "YouTube Music"
        self.mix_priority_var = ctk.StringVar(value="Ambas")  # "Extended" | "Official" | "Ambas"
        self.apply_priority_to_var = ctk.StringVar(value="Ambos")  # "CSV" | "URLs" | "Ambos"

        # Build UI (header, sidebar, main content)
        self._build_header()
        self._build_sidebar()
        self._build_main_area()

        # Logging setup
        logs_dir = app_data_path("logs")
        logs_dir.mkdir(parents=True, exist_ok=True)
        timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
        self.session_log_path = logs_dir / f"log_sesion_{timestamp}.txt"

        # Async UI queue
        self._ui_queue: queue.Queue = queue.Queue()
        self.after(100, self._poll_ui_queue)

        # Progress
        self.total_count = 0
        self.current_index = 0

        self._worker: Optional[DownloadWorker] = None

        # Cargar config al inicio (si existe)
        self.load_config()

        # Handler de cierre para guardar automáticamente
        try:
            self.protocol("WM_DELETE_WINDOW", self._on_closing)
        except Exception:
            pass

    # ---------------- UI building ----------------
    def _build_header(self) -> None:
        header = ctk.CTkFrame(self, height=60)
        header.pack(fill="x", side="top")
        title = ctk.CTkLabel(header, text=APP_NAME, font=("Segoe UI", 18, "bold"))
        title.pack(side="left", padx=12)
        self.status_label = ctk.CTkLabel(header, text=f"v{VERSION} — Listo", anchor="e")
        self.status_label.pack(side="right", padx=12)

    def _build_sidebar(self) -> None:
        side = ctk.CTkFrame(self, width=180)
        side.pack(fill="y", side="left", padx=(8,4), pady=8)
        btn_dl = ctk.CTkButton(side, text="Descargas", command=lambda: self.show_tab("Descargas"), height=40)
        btn_cfg = ctk.CTkButton(side, text="Configuración", command=lambda: self.show_tab("Configuración"), height=40)
        btn_faq = ctk.CTkButton(side, text="Instrucciones / FAQ", command=lambda: self.show_tab("Instrucciones / FAQ"), height=40)
        btn_dl.pack(padx=12, pady=(8,6))
        btn_cfg.pack(padx=12, pady=6)
        btn_faq.pack(padx=12, pady=6)
        ctk.CTkLabel(side, text="Acciones rápidas:", anchor="w").pack(padx=12, pady=(12,4))
        btn_browse = ctk.CTkButton(side, text="Abrir carpeta destino", command=self.open_dest_folder, height=36)
        btn_import_csv = ctk.CTkButton(side, text="Importar CSV (Exportify)", command=self.import_exportify_csv, height=36)
        btn_browse.pack(padx=12, pady=4)
        btn_import_csv.pack(padx=12, pady=4)

    def _build_main_area(self) -> None:
        self.main_frame = ctk.CTkFrame(self)
        self.main_frame.pack(fill="both", expand=True, side="left", padx=(4,12), pady=8)

        self.tabview = ctk.CTkTabview(self.main_frame)
        self.tabview.pack(expand=True, fill="both", padx=8, pady=8)
        self.tabview.add("Descargas")
        self.tabview.add("Configuración")
        self.tabview.add("Instrucciones / FAQ")
        self._build_download_tab(self.tabview.tab("Descargas"))
        self._build_settings_tab(self.tabview.tab("Configuración"))
        self._build_faq_tab(self.tabview.tab("Instrucciones / FAQ"))

    def show_tab(self, name: str) -> None:
        try:
            self.tabview.set(name)
        except Exception:
            pass

    # ---------------- Download Tab ----------------
    def _build_download_tab(self, parent) -> None:
        left = ctk.CTkFrame(parent)
        left.pack(side="left", fill="both", expand=True, padx=(10,6), pady=10)
        right = ctk.CTkFrame(parent, width=340)
        right.pack(side="left", fill="y", padx=(6,10), pady=10)

        ctk.CTkLabel(left, text="Pega aquí una o más URLs o búsquedas (una por línea):").pack(anchor="w", padx=6, pady=(8,4))
        self.urls_text = ctk.CTkTextbox(left, height=260)
        self.urls_text.pack(fill="both", expand=True, padx=6, pady=4)
        self.urls_text.bind("<KeyRelease>", self._update_url_counter)
        self.url_count_label = ctk.CTkLabel(left, text="0 líneas")
        self.url_count_label.pack(anchor="e", padx=6, pady=(0,8))

        dest_frame = ctk.CTkFrame(left)
        dest_frame.pack(fill="x", padx=6, pady=6)
        ctk.CTkLabel(dest_frame, text="Carpeta destino:").grid(row=0, column=0, padx=6, pady=6, sticky="w")
        self.dest_entry = ctk.CTkEntry(dest_frame, textvariable=self.dest_folder_var, width=520)
        self.dest_entry.grid(row=0, column=1, padx=6, pady=6, sticky="we")
        dest_frame.grid_columnconfigure(1, weight=1)
        def browse_dest():
            folder = filedialog.askdirectory(title="Selecciona carpeta de descargas")
            if folder:
                self.dest_folder_var.set(folder)
        browse_btn = ctk.CTkButton(dest_frame, text="Examinar", command=browse_dest)
        browse_btn.grid(row=0, column=2, padx=6, pady=6)

        btns = ctk.CTkFrame(left)
        btns.pack(pady=(6,12), padx=6, anchor="w")
        self.start_btn = ctk.CTkButton(btns, text="Comenzar descarga", command=self.start_downloads, height=42)
        self.start_btn.grid(row=0, column=0, padx=6)
        self.pause_btn = ctk.CTkButton(btns, text="Pausar", command=self.toggle_pause, height=42, fg_color="#0a84ff")
        self.pause_btn.grid(row=0, column=1, padx=6)
        self.cancel_btn = ctk.CTkButton(btns, text="Cancelar", command=self.cancel_downloads, height=42, fg_color="#d9534f")
        self.cancel_btn.grid(row=0, column=2, padx=6)

        prog_frame = ctk.CTkFrame(left)
        prog_frame.pack(fill="x", padx=6, pady=(4,8))
        self.progressbar = ctk.CTkProgressBar(prog_frame)
        self.progressbar.set(0)
        self.progressbar.pack(fill="x", padx=10, pady=(10,4))
        self.progress_label = ctk.CTkLabel(prog_frame, text="Esperando…")
        self.progress_label.pack(anchor="e", padx=10, pady=(0,10))

        ctk.CTkLabel(right, text="Log de la sesión:").pack(anchor="w", padx=10, pady=(8,4))
        self.log_text = ctk.CTkTextbox(right, state="disabled")
        self.log_text.pack(fill="both", expand=True, padx=10, pady=(0,10))

    # ---------------- Settings Tab ----------------
    def _build_settings_tab(self, parent) -> None:
        frm = ctk.CTkFrame(parent)
        frm.pack(fill="both", expand=True, padx=12, pady=12)

        ctk.CTkLabel(frm, text="Formato de salida:").grid(row=0, column=0, padx=8, pady=8, sticky="w")
        self.format_menu = ctk.CTkOptionMenu(frm, values=SUPPORTED_FORMATS, variable=self.output_format_var)
        self.format_menu.grid(row=0, column=1, padx=8, pady=8, sticky="w")

        ctk.CTkLabel(frm, text="Nombre de archivo:").grid(row=1, column=0, padx=8, pady=8, sticky="w")
        self.keep_chk = ctk.CTkCheckBox(frm, text="Mantener nombre original (desactiva las reglas DJ)", variable=self.keep_original_var)
        self.keep_chk.grid(row=1, column=1, padx=8, pady=8, sticky="w")

        self.dj_chk = ctk.CTkCheckBox(frm, text="Modificar nombre usando reglas DJ", variable=self.dj_rules_var)
        self.dj_chk.grid(row=2, column=1, padx=8, pady=8, sticky="w")
        def show_dj_rules():
            self._show_dj_rules_modal()
        dj_help_btn = ctk.CTkButton(frm, text="Ver reglas", command=show_dj_rules, width=110)
        dj_help_btn.grid(row=2, column=2, padx=8, pady=8, sticky="w")

        ctk.CTkLabel(frm, text="cookies.txt (SoundCloud):").grid(row=3, column=0, padx=8, pady=8, sticky="w")
        cookies_entry = ctk.CTkEntry(frm, textvariable=self.cookies_path_var, width=420)
        cookies_entry.grid(row=3, column=1, padx=8, pady=8, sticky="w")
        def browse_cookies():
            file = filedialog.askopenfilename(title="Selecciona cookies.txt", filetypes=[["cookies.txt", "*.txt"], ["Todos los archivos", "*.*"]])
            if file:
                self.cookies_path_var.set(file)
        cookies_btn = ctk.CTkButton(frm, text="Importar…", command=browse_cookies)
        cookies_btn.grid(row=3, column=2, padx=8, pady=8, sticky="w")

        ctk.CTkLabel(frm, text="Delay entre descargas (segundos):").grid(row=4, column=0, padx=8, pady=8, sticky="w")
        try:
            import tkinter as tk
            spin = tk.Spinbox(frm, from_=0, to=600, increment=1, textvariable=self.delay_var, width=8)
            spin.grid(row=4, column=1, padx=8, pady=8, sticky="w")
        except Exception:
            delay_entry = ctk.CTkEntry(frm, textvariable=self.delay_var, width=80)
            delay_entry.grid(row=4, column=1, padx=8, pady=8, sticky="w")
        ctk.CTkLabel(frm, text="(Recomendado: 15s para evitar bloqueos)").grid(row=4, column=2, padx=8, pady=8, sticky="w")

        self.embed_chk = ctk.CTkCheckBox(frm, text="Incluir metadatos cuando sea posible", variable=self.embed_metadata_var)
        self.embed_chk.grid(row=5, column=1, padx=8, pady=8, sticky="w")

        # v1.4 – nuevas opciones
        ctk.CTkLabel(frm, text="Fuente de búsqueda:").grid(row=6, column=0, padx=8, pady=8, sticky="w")
        self.source_menu = ctk.CTkOptionMenu(frm, values=["YouTube", "YouTube Music"], variable=self.search_source_var)
        self.source_menu.grid(row=6, column=1, padx=8, pady=8, sticky="w")

        ctk.CTkLabel(frm, text="Prioridad de versión DJ:").grid(row=7, column=0, padx=8, pady=8, sticky="w")
        self.priority_menu = ctk.CTkOptionMenu(frm, values=["Extended", "Official", "Ambas"], variable=self.mix_priority_var)
        self.priority_menu.grid(row=7, column=1, padx=8, pady=8, sticky="w")

        ctk.CTkLabel(frm, text="Aplicar prioridad a:").grid(row=8, column=0, padx=8, pady=8, sticky="w")
        self.apply_priority_menu = ctk.CTkOptionMenu(frm, values=["CSV", "URLs", "Ambos"], variable=self.apply_priority_to_var)
        self.apply_priority_menu.grid(row=8, column=1, padx=8, pady=8, sticky="w")

        notes = (
            "Recomendación: para audio sin pérdidas o uso DJ, usa WAV/FLAC.\n"
            "MP3 320kbps es compatible y ligero. M4A/AAC para librerías Apple.\n"
            "Coloca yt-dlp.exe y ffmpeg/bin/ffmpeg.exe en assets/.\n"
            "‘Fuente de búsqueda’ controla si se fuerza music.youtube.com.\n"
            "‘Prioridad de versión’ intenta Extended/Club Mix, Official o Ambas.\n"
            "‘Aplicar prioridad a’ decide si estas reglas aplican a CSV, URLs o ambos."
        )
        notes_label = ctk.CTkLabel(frm, text=notes, justify="left")
        notes_label.grid(row=9, column=0, columnspan=3, padx=8, pady=(16,8), sticky="w")

        # Botón para guardar configuración manualmente
        save_cfg_btn = ctk.CTkButton(frm, text="Guardar configuración", command=self.save_config, width=160)
        save_cfg_btn.grid(row=10, column=1, padx=8, pady=12, sticky="w")

        for i in range(3):
            frm.grid_columnconfigure(i, weight=0)
        frm.grid_columnconfigure(1, weight=1)

    def _show_dj_rules_modal(self) -> None:
        win = ctk.CTkToplevel(self)
        win.title("Reglas DJ")
        win.geometry("640x420")
        txt = (
            "Reglas DJ (aplicadas si 'Modificar nombre usando reglas DJ' está activado):\n\n"
            "1) Elimina numeraciones y guiones/guiones bajos iniciales (ej. '01 -', '03_-_').\n"
            "2) Normaliza separadores de artistas (ft, feat, x, &, vs) y usa COMA ',' para separar artistas.\n"
            "3) Combina modificadores dentro de [ ] y ( ) en un único bloque final entre paréntesis.\n"
            "4) Convierte TODO A MAYÚSCULAS.\n"
            "5) Formato final: ARTISTA[S] - TÍTULO (MODIFICADOR)\n\n"
            "Ejemplo:\n"
            "Original: 01_ft. Artist A x Artist B - track_title (radio edit) [2021]\n"
            "Resultado: ARTIST A, ARTIST B - TRACK TITLE (RADIO EDIT 2021)\n"
        )
        lbl = ctk.CTkLabel(win, text=txt, justify="left")
        lbl.pack(padx=12, pady=12, anchor="nw")
        btn = ctk.CTkButton(win, text="Cerrar", command=win.destroy)
        btn.pack(pady=8)

    # ---------------- FAQ / Instrucciones Tab ----------------
    def _build_faq_tab(self, parent) -> None:
        frm = ctk.CTkFrame(parent)
        frm.pack(fill="both", expand=True, padx=12, pady=12)
        text = (
            "Instrucciones / FAQ\n\n"
            "Uso de cookies.txt (SoundCloud):\n"
            " - Exporta tus cookies del navegador con una extensión tipo 'cookies.txt' y cárgalas en Configuración.\n\n"
            "Delay entre descargas:\n"
            " - Recomendado 15s para evitar bloqueos.\n\n"
            "Importar CSV de Spotify (Exportify):\n"
            " - Exporta tu playlist como CSV (contiene título y artista).\n"
            " - Usa 'Importar CSV (Exportify)'. Se creará una subcarpeta con el nombre del CSV.\n"
            " - Según Configuración, la búsqueda usará YouTube o YouTube Music y priorizará Extended/Official/Ambas.\n\n"
            "Notas técnicas:\n"
            " - yt-dlp.exe y ffmpeg deben estar en assets/ (o ajusta la ruta).\n"
            " - La app es portable y compilable con PyInstaller.\n"
        )
        lbl = ctk.CTkLabel(frm, text=text, justify="left")
        lbl.pack(fill="both", expand=True, padx=6, pady=6)

    # ---------------- UI helpers ----------------
    def _update_url_counter(self, event=None) -> None:
        lines = [ln.strip() for ln in self.urls_text.get("1.0", "end").splitlines() if ln.strip()]
        self.url_count_label.configure(text=f"{len(lines)} línea(s)")

    def open_dest_folder(self) -> None:
        folder = Path(self.dest_folder_var.get())
        if folder.exists():
            try:
                if sys.platform.startswith("win"):
                    os.startfile(folder)  # type: ignore
                elif sys.platform.startswith("darwin"):
                    subprocess.run(["open", str(folder)])
                else:
                    subprocess.run(["xdg-open", str(folder)])
            except Exception as e:
                messagebox.showerror(APP_NAME, f"No se pudo abrir la carpeta: {e}")
        else:
            messagebox.showwarning(APP_NAME, "La carpeta destino no existe.")

    # ---------------- Construcción de búsquedas v1.4 ----------------
    def _build_search_query(self, artist: Optional[str], title: Optional[str]) -> str:
        base = ""
        if artist and title:
            base = f"{artist} - {title}"
        else:
            base = (title or artist or "").strip()

        # Forzar site:music.youtube.com solo si la opción está activa
        if self.search_source_var.get() == "YouTube Music":
            base += " site:music.youtube.com"

        # Usamos ytsearch15 para tener candidatos; la priorización se hace en _maybe_resolve_search
        return f"ytsearch15:{base}"

    def _build_search_query_from_text(self, raw_text: str) -> str:
        q = raw_text.strip()
        if not q:
            return ""
        if self.search_source_var.get() == "YouTube Music":
            q += " site:music.youtube.com"
        return f"ytsearch15:{q}"

    # ---------------- Download control flow ----------------
    def start_downloads(self) -> None:
        raw_lines = [ln.strip() for ln in self.urls_text.get("1.0", "end").splitlines() if ln.strip()]
        if not raw_lines:
            messagebox.showwarning(APP_NAME, "Ingresa al menos una línea (URL o búsqueda).")
            return

        dest = Path(self.dest_folder_var.get()).expanduser()
        try:
            dest.mkdir(parents=True, exist_ok=True)
        except Exception as e:
            messagebox.showerror(APP_NAME, f"No se pudo crear la carpeta destino: {e}")
            return

        cookies_path = Path(self.cookies_path_var.get()).expanduser() if self.cookies_path_var.get().strip() else None

        # Construir tareas: si es URL la dejamos; si es texto y se aplica priorización a URLs/Ambos, usar ytsearch15
        tasks: List[str] = []
        apply_urls = self.apply_priority_to_var.get() in ("URLs", "Ambos")
        for line in raw_lines:
            if _looks_like_url(line):
                tasks.append(line)
            else:
                if apply_urls:
                    tasks.append(self._build_search_query_from_text(line))
                else:
                    # Búsqueda simple (tomar primer resultado)
                    if self.search_source_var.get() == "YouTube Music":
                        line += " site:music.youtube.com"
                    tasks.append(f"ytsearch1:{line}")

        # Disable start btn while running
        self.start_btn.configure(state="disabled")
        self.progressbar.set(0)
        self.progress_label.configure(text="Preparando…")

        worker = DownloadWorker(
            app=self,
            tasks=tasks,
            dest_folder=dest,
            output_format=self.output_format_var.get(),
            keep_original_names=self.keep_original_var.get(),
            cookies_path=cookies_path,
            log_path=self.session_log_path,
            delay_seconds=self.delay_var.get(),
            dj_rules=self.dj_rules_var.get(),
            embed_metadata=self.embed_metadata_var.get(),
            selection_mode=self.mix_priority_var.get(),
        )
        self._worker = worker
        worker.start()
        self.status_label.configure(text="Descargando...")

    def toggle_pause(self) -> None:
        if not self._worker:
            return
        if self._worker.is_paused():
            self._worker.resume()
            self.pause_btn.configure(text="Pausar")
        else:
            self._worker.pause()
            self.pause_btn.configure(text="Reanudar")

    def cancel_downloads(self) -> None:
        if not self._worker:
            return
        if messagebox.askyesno(APP_NAME, "¿Deseas cancelar las descargas en curso?"):
            self._worker.stop()
            self.start_btn.configure(state="normal")
            self.status_label.configure(text="Cancelado por usuario")

    def set_progress(self, current: int, total: int) -> None:
        self.total_count = total
        self.current_index = current
        pct = 0 if total == 0 else (current / total)
        self.progressbar.set(pct)
        percent = int(pct * 100)
        self.progress_label.configure(text=f"Canción {current} de {total} ({percent}%)")

    def increment_progress(self, current: int, total: int) -> None:
        self.safe_call(lambda: self.set_progress(current, total))

    def append_log_ui(self, text: str) -> None:
        def _do():
            self.log_text.configure(state="normal")
            self.log_text.insert("end", text)
            self.log_text.see("end")
            self.log_text.configure(state="disabled")
        self.safe_call(_do)

    def finish_with_message(self, log_path: Path, completed: int, errors: int) -> None:
        def _do():
            self.start_btn.configure(state="normal")
            self.status_label.configure(text="Listo")
            messagebox.showinfo(APP_NAME, f"Descargas finalizadas. {completed} completadas, {errors} con error.\nLog: {log_path}")
        self.safe_call(_do)

    def safe_call(self, fn) -> None:
        """Execute fn in UI thread via queue."""
        self._ui_queue.put(fn)

    def _poll_ui_queue(self) -> None:
        try:
            while True:
                fn = self._ui_queue.get_nowait()
                try:
                    fn()
                except Exception:
                    pass
        except queue.Empty:
            pass
        self.after(80, self._poll_ui_queue)

    # ---------------- CSV Import (Exportify) ----------------
    def import_exportify_csv(self) -> None:
        file = filedialog.askopenfilename(title="Selecciona CSV de Exportify", filetypes=[["csv files", "*.csv"], ["All files", "*.*"]])
        if not file:
            return
        try:
            with open(file, newline='', encoding='utf-8') as csvfile:
                reader = csv.DictReader(csvfile)
                rows = list(reader)
        except Exception as e:
            messagebox.showerror(APP_NAME, f"No se pudo leer el CSV: {e}")
            return
        if not rows:
            messagebox.showwarning(APP_NAME, "CSV vacío o no reconocido.")
            return

        queries: List[str] = []
        apply_csv = self.apply_priority_to_var.get() in ("CSV", "Ambos")

        for r in rows:
            title = r.get('Track Name') or r.get('track_name') or r.get('title') or r.get('Title') or r.get('track') or r.get('Track')
            artist = r.get('Artist') or r.get('artist') or r.get('Artist Name') or r.get('artistName')
            album = r.get('Album') or r.get('album') or r.get('ALBUM')  # no usado, pero disponible

            if title and artist:
                if apply_csv:
                    queries.append(self._build_search_query(artist, title))
                else:
                    base = f"{artist} - {title}"
                    if self.search_source_var.get() == "YouTube Music":
                        base += " site:music.youtube.com"
                    queries.append(f"ytsearch1:{base}")
            elif title:
                if apply_csv:
                    queries.append(self._build_search_query(None, title))
                else:
                    base = title
                    if self.search_source_var.get() == "YouTube Music":
                        base += " site:music.youtube.com"
                    queries.append(f"ytsearch1:{base}")

        if not queries:
            messagebox.showwarning(APP_NAME, "No se pudieron extraer títulos/artistas del CSV.")
            return

        csv_name = Path(file).stem
        subfolder = Path(self.dest_folder_var.get()) / sanitize_folder_name(csv_name)
        subfolder.mkdir(parents=True, exist_ok=True)

        cookies_path = Path(self.cookies_path_var.get()).expanduser() if self.cookies_path_var.get().strip() else None
        self.start_btn.configure(state="disabled")
        worker = DownloadWorker(
            app=self,
            tasks=queries,
            dest_folder=subfolder,
            output_format=self.output_format_var.get(),
            keep_original_names=self.keep_original_var.get(),
            cookies_path=cookies_path,
            log_path=self.session_log_path,
            delay_seconds=self.delay_var.get(),
            dj_rules=self.dj_rules_var.get(),
            embed_metadata=self.embed_metadata_var.get(),
            selection_mode=self.mix_priority_var.get(),
        )
        self._worker = worker
        worker.start()
        self.status_label.configure(text=f"Importando CSV: {csv_name}")

    # ---------------- Config persistente ----------------
    def _config_path(self) -> Path:
        return app_data_path("config.json")

    def load_config(self) -> None:
        cfg_path = self._config_path()
        try:
            if not cfg_path.exists():
                return
            with open(cfg_path, "r", encoding="utf-8") as f:
                data = json.load(f)
            # Mapear valores
            self.output_format_var.set(data.get("format", self.output_format_var.get()))
            self.keep_original_var.set(bool(data.get("keep_original", self.keep_original_var.get())))
            self.dj_rules_var.set(bool(data.get("dj_rules", self.dj_rules_var.get())))
            self.cookies_path_var.set(data.get("cookies_path", self.cookies_path_var.get()))
            self.dest_folder_var.set(data.get("dest_folder", self.dest_folder_var.get()))
            try:
                self.delay_var.set(int(data.get("delay", self.delay_var.get())))
            except Exception:
                pass
            self.embed_metadata_var.set(bool(data.get("embed_metadata", self.embed_metadata_var.get())))
            self.search_source_var.set(data.get("search_source", self.search_source_var.get()))
            self.mix_priority_var.set(data.get("mix_priority", self.mix_priority_var.get()))
            self.apply_priority_to_var.set(data.get("apply_priority_to", self.apply_priority_to_var.get()))
        except Exception as e:
            self.append_log_ui(f"[WARN] No se pudo cargar config.json: {e}\n")

    def save_config(self) -> None:
        cfg_path = self._config_path()
        data = {
            "format": self.output_format_var.get(),
            "keep_original": bool(self.keep_original_var.get()),
            "dj_rules": bool(self.dj_rules_var.get()),
            "cookies_path": self.cookies_path_var.get(),
            "dest_folder": self.dest_folder_var.get(),
            "delay": int(self.delay_var.get()),
            "embed_metadata": bool(self.embed_metadata_var.get()),
            "search_source": self.search_source_var.get(),
            "mix_priority": self.mix_priority_var.get(),
            "apply_priority_to": self.apply_priority_to_var.get(),
        }
        try:
            with open(cfg_path, "w", encoding="utf-8") as f:
                json.dump(data, f, indent=2, ensure_ascii=False)
            self.append_log_ui(f"[INFO] Configuración guardada en {cfg_path}\n")
        except Exception as e:
            messagebox.showerror(APP_NAME, f"No se pudo guardar la configuración: {e}")

    def _on_closing(self) -> None:
        try:
            self.save_config()
        except Exception:
            pass
        try:
            if self._worker and self._worker.is_alive():
                if messagebox.askyesno(APP_NAME, "Hay descargas en curso. ¿Cerrar y cancelar?"):
                    self._worker.stop()
                else:
                    return
        except Exception:
            pass
        self.destroy()

# ---------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------
def main() -> None:
    app = SetSnatcherApp()
    app.mainloop()

if __name__ == "__main__":
    main()
