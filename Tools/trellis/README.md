# Obraz → surowa siatka na RTX 2080 Ti

1. Użyj lokalnej instalacji ComfyUI-Easy-Install z węzłem ComfyUI-Trellis2 i pobranymi wagami microsoft/TRELLIS.2-4B. Nie uruchamiaj serwera. Wejście to pojedynczy obiekt PNG RGBA z przezroczystym tłem.
2. Sprawdź dostępny RAM (minimum 12 GiB) i wolną pamięć GPU (poranna studnia zajęła ok. 5,6 GiB VRAM). Zapowiedz użycie GPU w Wiadomościach w TASKS.md. Uruchom z katalogu projektu w PowerShell.

```powershell
python -c "import psutil; print(psutil.virtual_memory().available / 2**30)"
nvidia-smi
& F:/AI/ComfyUI-Easy-Install/python_embeded/python.exe -u Tools/trellis/generate.py Tools/trellis/inputs/ono.png AgentScripts/gpt1N/ono.ply
```

3. Po zakończeniu usuń zapowiedź. Każdy model uruchamiaj osobno, ze świeżą ścieżką wyjściową. Opcja `--base` zmienia ścieżkę do katalogu ComfyUI. Domyślne ziarno 1977 można zmienić przez `--seed`.
4. Obejrzyj PLY w Blenderze. Sprawdź otwory, usuń odłączone fragmenty, zredukuj siatkę do 20 tys. trójkątów (ręka do 10 tys.), ustaw skalę i punkt obrotu, rozłóż UV i przypisz mapy PBR 1K. Wzorzec eksportu FBX znajdziesz w `Tools/blender/props/courtyard.py`. Do Assets trafia gotowy model. Surowe PLY pozostają lokalnie.

Skrypt odtwarza próbę ze studnią z pakietu H. Używa 512 px, 10 kroków struktury i 10 kształtu, bez generowania tekstur. W obrębie procesu zastępuje splot FlexGEMM oraz tablicę o_voxel operacjami PyTorch. Dekoduje kształt bezpośrednio przez decode_shape_slat, pomijając CuMesh.fill_holes. Nie modyfikuje instalacji. Sprawdzono splot i wyszukiwanie na CPU. Pełny przebieg tej wersji czeka na dostępny RAM.
