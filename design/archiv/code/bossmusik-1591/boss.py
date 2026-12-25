def _boss(probe, quelle, ziel, mehr, decke):
    """Ueber eine WAV-Zwischendatei kodiert: direkt aus dem Begrenzer bekommt die OGG-Datei schiefe Zeitstempel und
    meldet 131 Abtastwerte zu viel - die Sprungmarken der Bossmusik brauchen die Laenge auf den Abtastwert."""
    mitte = ziel.with_suffix(".mitte.wav")
    probe.laute(quelle, mitte, mehr, decke, ["-c:a", "pcm_f32le", *BITGENAU])
    subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-v", "error", "-y", "-i", str(mitte), "-c:a", "libvorbis",
                    "-q:a", "6", *BITGENAU, str(ziel)], check=True, timeout=600)
    mitte.unlink()
