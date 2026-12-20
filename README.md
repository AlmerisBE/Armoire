# Armoire

Plugin Dalamud pour **Final Fantasy XIV** dédié à la **résolution de conflits Penumbra**, au **remplacement d'objets Vanilla** et à la **gestion / au partage de tenues (Outfits)** avec **Glamourer**.

## Fonctionnalités

- **Détection de conflits Penumbra** : analyse des collections actives et de leur hiérarchie d'héritage, incluant les conflits mutuels à priorité égale et les groupes d'options (`Single` / `Multi`).
- **Inspection détaillée & résolution par swap Vanilla** : vue « Fiche d'équipement » et vue « Fichiers avancée », recherche d'objets Vanilla disponibles sans conflit, patching JSON/binaire non destructif avec sauvegardes `.armoire_bak` et réinitialisation en un clic.
- **Héritage de textures** : détection des modèles `.mdl` sans textures/matériaux et sélection d'un mod fournisseur de textures.
- **Intégration Glamourer** : équipement instantané d'une pièce individuelle ou d'un mod complet en jeu.
- **Bibliothèque de tenues & partage** : capture de la tenue active (Glamourer + dépendances Penumbra), filtrage des mods/pièces ignorés, export et import via codes compressés `armoire_v1:`.
- **Multilingue** : Français, Anglais, Allemand et Japonais (`En`, `Fr`, `De`, `Ja`).

## Installation (Dépôt Dalamud personnalisé)

1. En jeu, ouvrez `/xlsettings` → onglet **Expérimental**.
2. Ajoutez l'URL du dépôt personnalisé dans *Dépôts de plugins personnalisés* :
   ```text
   https://ffxiv.plugins.almeris.net/repo.json
   ```
3. Ouvrez `/xlplugins`, recherchez **Armoire** et installez-le.
4. Utilisez `/armoire` en jeu pour ouvrir la fenêtre principale.

### Prérequis en jeu
- **Penumbra** (requis pour la détection et la résolution de conflits)
- **Glamourer** (requis pour l'équipement direct et la capture/application de tenues)

## Architecture & Développement

- **Stack** : C# / .NET 10 (`net10.0-windows`), `Dalamud.NET.Sdk` (API Level 15), `Penumbra.Api`, `Glamourer.Api`, `Microsoft.Extensions.DependencyInjection`.
- **Architecture** : Vertical Slice Architecture (`Armoire/Features/*`) avec séparation MVP (vues `Dalamud.Bindings.ImGui` découplées des presenters) pour permettre les tests unitaires headless avec **xUnit** et **NSubstitute**.

### Compilation et tests

```powershell
dotnet restore
dotnet test --configuration Release
dotnet build --configuration Release
```

## Communauté & Licence

- **Discord** : [Rejoindre le serveur Discord](https://discord.gg/2pgppfVmCu)
- **Licence** : [AGPL-3.0-or-later](LICENSE.md)
