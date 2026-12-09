"""
Génère les images de fond de l'application (aucune photo, aucune IA : uniquement du calcul de bruit).
    python tools/textures.py
Écrit dans SmartParking/Assets :
    fond_page.jpg     graphite sombre (toutes les pages)
    fond_parking.jpg  béton gris uni (niveaux 2 et 3, publics)
    fond_vip.jpg      marbre noir veiné de blanc (niveau 1, abonnés)
Les fonds des niveaux sont en 3840 × 2560 (net même sur un écran 4K ou zoomé à 150 %).
Dépendances : pip install numpy pillow
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

DOSSIER = Path(__file__).resolve().parent.parent / "SmartParking" / "Assets"
rnd = np.random.default_rng(7)


def bruit(h, w, echelle):
    """Bruit lisse : une petite grille aléatoire agrandie (interpolation bicubique). Valeurs dans [0, 1].
    Calcul en nombres décimaux (mode « F ») : pas de marches d'escalier dans les veines du marbre."""
    gh, gw = max(2, h // echelle + 2), max(2, w // echelle + 2)
    grille = Image.fromarray(rnd.random((gh, gw)).astype(np.float32), mode="F")
    return np.clip(np.asarray(grille.resize((w, h), Image.BICUBIC), dtype=np.float32), 0, 1)


def fractal(h, w, echelles, poids):
    total = sum(p * bruit(h, w, e) for e, p in zip(echelles, poids))
    return total / sum(poids)


def vignette(h, w, force):
    y, x = np.mgrid[0:h, 0:w]
    d = np.sqrt(((x - w / 2) / (w / 2)) ** 2 + ((y - h / 2) / (h / 2)) ** 2)
    return 1 - force * np.clip(d / 1.4, 0, 1) ** 2


def enregistrer(rgb, nom):
    image = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8))
    image.save(DOSSIER / nom, quality=92, optimize=True, subsampling=0)
    print("écrit", DOSSIER / nom)


def fond_page(w=2560, h=1440):
    """Graphite très sombre, légèrement brossé : presque uni."""
    base = np.array([18, 20, 23], np.float32)
    brosse = np.asarray(Image.fromarray((rnd.random((h, w)) * 255).astype(np.uint8))
                        .filter(ImageFilter.BoxBlur(1)).resize((w, h)), np.float32) / 255.0
    brosse = np.asarray(Image.fromarray((brosse * 255).astype(np.uint8)).resize((w // 8, h)).resize((w, h)), np.float32) / 255
    valeur = (brosse - 0.5) * 3 + (fractal(h, w, [400, 120], [1, 0.5]) - 0.5) * 5
    rgb = base[None, None, :] + valeur[..., None]
    rgb *= vignette(h, w, 0.35)[..., None]
    enregistrer(rgb, "fond_page.jpg")


def fond_beton(w=3840, h=2560):
    """Béton gris de parking : grain, granulats, taches d'huile, traces de pneus et joints de dalle."""
    k = w / 1920                                                              # facteur d'échelle (dessiné pour 1920 px)
    base = np.array([62, 64, 67], np.float32)
    valeur = (fractal(h, w, [int(320 * k), int(90 * k), int(30 * k)], [1.0, 0.6, 0.4]) - 0.5) * 22
    valeur += (rnd.random((h, w)).astype(np.float32) - 0.5) * 9            # grain fin
    granulats = rnd.random((h, w)) < 0.004
    clairs = np.asarray(Image.fromarray((granulats * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8 * k)), np.float32)
    valeur += clairs / 255 * 26 * np.where(rnd.random((h, w)) < 0.5, 1, -0.8)

    taches = Image.new("L", (w, h), 0)
    dessin = ImageDraw.Draw(taches)
    for _ in range(14):                                                       # taches d'huile
        cx, cy, r = rnd.integers(0, w), rnd.integers(0, h), rnd.integers(30, 110) * k
        dessin.ellipse([cx - r, cy - r * 0.7, cx + r, cy + r * 0.7], fill=int(rnd.integers(60, 140)))
    for _ in range(6):                                                        # traces de pneus
        x0, y0 = rnd.integers(0, w), rnd.integers(0, h)
        points = [(x0 + i * 60 * k, y0 + 120 * k * np.sin(i / 5 + x0)) for i in range(40)]
        dessin.line(points, fill=40, width=int(rnd.integers(14, 24) * k))
    taches = np.asarray(taches.filter(ImageFilter.GaussianBlur(18 * k)), np.float32) / 255
    valeur -= taches * 20

    pas = int(480 * k)                                                        # joints de dalle
    joints = np.zeros((h, w), np.float32)
    joints[:, ::pas] = 1
    joints[::pas, :] = 1
    joints = np.asarray(Image.fromarray((joints * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2 * k)), np.float32) / 255
    valeur -= joints * 18

    rgb = base[None, None, :] + valeur[..., None]
    rgb *= vignette(h, w, 0.25)[..., None]
    enregistrer(rgb, "fond_parking.jpg")


def fond_marbre(w=3840, h=2560):
    """Marbre noir (type Nero Marquina) veiné de blanc : quelques veines fines, en diagonale, qui apparaissent et s'effacent."""
    k = w / 1920                                                              # facteur d'échelle (dessiné pour 1920 px)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    turbulence = fractal(h, w, [int(700 * k), int(320 * k), int(130 * k), int(40 * k)], [1, 0.5, 0.2, 0.05])
    v1 = np.sin((x * 0.62 + y * 0.78) / (230 * k) + turbulence * 3.4)
    masque1 = np.clip((fractal(h, w, [int(500 * k), int(200 * k)], [1, 0.4]) - 0.38) * 3, 0, 1)    # la veine s'efface
    veines = (1 - np.abs(v1)) ** 70 * masque1
    turbulence2 = fractal(h, w, [int(400 * k), int(150 * k), int(60 * k), int(20 * k)], [1, 0.5, 0.25, 0.06])
    v2 = np.sin((x * -0.35 + y * 0.94) / (120 * k) + turbulence2 * 4.0)
    masque2 = np.clip((fractal(h, w, [int(350 * k), int(120 * k)], [1, 0.5]) - 0.5) * 3, 0, 1)
    veines2 = (1 - np.abs(v2)) ** 110 * masque2 * 0.55
    nuages = (fractal(h, w, [int(520 * k), int(160 * k), int(40 * k)], [1, 0.5, 0.2]) - 0.5) * 12
    nuages += (rnd.random((h, w)).astype(np.float32) - 0.5) * 3              # grain très fin de la pierre polie

    base = np.array([14, 14, 16], np.float32)
    rgb = base[None, None, :] + nuages[..., None]
    intensite = np.clip(veines + veines2, 0, 1)
    flou = np.asarray(Image.fromarray((intensite * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5 * k)), np.float32) / 255
    intensite = np.clip(intensite * 0.85 + flou * 0.35, 0, 1)              # trait net + léger halo
    blanc = np.array([196, 196, 200], np.float32)
    rgb = rgb * (1 - intensite[..., None]) + blanc[None, None, :] * intensite[..., None]
    rgb += (np.clip(1 - (x + y) / (w + h) * 1.6, 0, 1) * 7)[..., None]       # reflet du poli
    rgb *= vignette(h, w, 0.3)[..., None]
    enregistrer(rgb, "fond_vip.jpg")


if __name__ == "__main__":
    DOSSIER.mkdir(parents=True, exist_ok=True)
    fond_page()
    fond_beton()
    fond_marbre()
