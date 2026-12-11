namespace Sampo.Presentation.Localization;

/// <summary>Every text of the window and the tray menu, in French, English and German.</summary>
internal static class Translations
{
    public static readonly IReadOnlyList<string> Languages = new[] { "fr", "en", "de" };

    /// <summary>Key, then the text in French, English and German. Keys are the <see cref="UiText"/> property names.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Texts = new Dictionary<string, string[]>
    {
        // Navigation and header
        ["NavGallery"] = new[] { "Galerie", "Gallery", "Galerie" },
        ["NavFolders"] = new[] { "Dossiers", "Folders", "Ordner" },
        ["NavMonitors"] = new[] { "Écrans", "Monitors", "Bildschirme" },
        ["NavRotation"] = new[] { "Rotation", "Rotation", "Wechsel" },
        ["NavSettings"] = new[] { "Réglages", "Settings", "Einstellungen" },
        ["NextButton"] = new[] { "Image suivante", "Next wallpaper", "Nächstes Bild" },
        ["PauseButton"] = new[] { "Pause", "Pause", "Pausieren" },
        ["ResumeButton"] = new[] { "Reprendre", "Resume", "Fortsetzen" },
        ["StatusNextAt"] = new[] { "Prochain changement à {0}", "Next change at {0}", "Nächster Wechsel um {0}" },
        ["StatusNextOn"] = new[] { "Prochain changement le {0}", "Next change on {0}", "Nächster Wechsel am {0}" },
        ["StatusPaused"] = new[] { "En pause", "Paused", "Pausiert" },
        ["StatusOnDemand"] = new[] { "Changement à la demande", "Changes on demand", "Wechsel auf Anfrage" },
        ["StatusScanning"] = new[] { "Recherche des images…", "Looking for images…", "Bilder werden gesucht …" },

        // Tray menu
        ["TrayNext"] = new[] { "Image suivante", "Next wallpaper", "Nächstes Bild" },
        ["TrayPause"] = new[] { "Mettre en pause", "Pause", "Pausieren" },
        ["TrayResume"] = new[] { "Reprendre la rotation", "Resume rotation", "Wechsel fortsetzen" },
        ["TrayOpen"] = new[] { "Ouvrir Sampo", "Open Sampo", "Sampo öffnen" },
        ["TrayQuit"] = new[] { "Quitter", "Quit", "Beenden" },

        // Gallery
        ["GallerySearch"] = new[] { "Rechercher une image", "Search images", "Bilder suchen" },
        ["FilterAll"] = new[] { "Toutes", "All", "Alle" },
        ["FilterFavorites"] = new[] { "Favoris", "Favorites", "Favoriten" },
        ["FilterExcluded"] = new[] { "Exclues", "Excluded", "Ausgeschlossen" },
        ["FilterRecent"] = new[] { "Récentes", "Recent", "Zuletzt" },
        ["AllFolders"] = new[] { "Tous les dossiers", "All folders", "Alle Ordner" },
        ["GallerySummary"] = new[] { "{0} images · {1} favoris · {2} exclues", "{0} images · {1} favorites · {2} excluded", "{0} Bilder · {1} Favoriten · {2} ausgeschlossen" },
        ["GalleryEmpty"] = new[] { "Aucune image ne correspond.", "No image matches.", "Kein Bild passt." },
        ["GalleryNoFolder"] = new[] { "Ajoutez un dossier d'images pour commencer.", "Add a folder of images to begin.", "Fügen Sie einen Bilderordner hinzu, um zu beginnen." },
        ["Favorite"] = new[] { "Ajouter aux favoris", "Add to favorites", "Zu Favoriten hinzufügen" },
        ["Unfavorite"] = new[] { "Retirer des favoris", "Remove from favorites", "Aus Favoriten entfernen" },
        ["Exclude"] = new[] { "Exclure de la rotation", "Exclude from rotation", "Vom Wechsel ausschließen" },
        ["Include"] = new[] { "Réintégrer dans la rotation", "Put back in rotation", "Wieder in den Wechsel aufnehmen" },
        ["ShowOnAll"] = new[] { "Afficher sur tous les écrans", "Show on all monitors", "Auf allen Bildschirmen zeigen" },
        ["ShowOnMonitor"] = new[] { "Afficher sur l'écran {0}", "Show on monitor {0}", "Auf Bildschirm {0} zeigen" },
        ["RevealInExplorer"] = new[] { "Afficher dans l'Explorateur", "Show in File Explorer", "Im Explorer zeigen" },
        ["ThumbnailSize"] = new[] { "Taille des vignettes", "Thumbnail size", "Vorschaugröße" },
        ["OnScreenNow"] = new[] { "À l'écran", "On screen", "Angezeigt" },

        // Folders
        ["FoldersTitle"] = new[] { "Dossiers d'images", "Image folders", "Bilderordner" },
        ["FoldersHint"] = new[] { "Sampo prend les images de ces dossiers. Rien ne quitte votre ordinateur.", "Sampo takes images from these folders. Nothing leaves your computer.", "Sampo nimmt die Bilder aus diesen Ordnern. Nichts verlässt Ihren Computer." },
        ["AddFolder"] = new[] { "Ajouter un dossier", "Add a folder", "Ordner hinzufügen" },
        ["RemoveFolder"] = new[] { "Retirer", "Remove", "Entfernen" },
        ["IncludeSubfolders"] = new[] { "Avec les sous-dossiers", "Include subfolders", "Mit Unterordnern" },
        ["FolderImageCount"] = new[] { "{0} images", "{0} images", "{0} Bilder" },
        ["FolderMissing"] = new[] { "Dossier introuvable", "Folder not found", "Ordner nicht gefunden" },
        ["ExcludedFoldersTitle"] = new[] { "Dossiers exclus", "Excluded folders", "Ausgeschlossene Ordner" },
        ["ExcludedFoldersHint"] = new[] { "Les images de ces dossiers ne sont jamais choisies.", "Images in these folders are never picked.", "Bilder in diesen Ordnern werden nie gewählt." },
        ["AddExcludedFolder"] = new[] { "Exclure un dossier", "Exclude a folder", "Ordner ausschließen" },
        ["Rescan"] = new[] { "Actualiser", "Refresh", "Aktualisieren" },

        // Monitors
        ["MonitorsTitle"] = new[] { "Écrans", "Monitors", "Bildschirme" },
        ["MonitorName"] = new[] { "Écran {0}", "Monitor {0}", "Bildschirm {0}" },
        ["MonitorDetails"] = new[] { "{0} × {1}, {2}", "{0} × {1}, {2}", "{0} × {1}, {2}" },
        ["Landscape"] = new[] { "paysage", "landscape", "Querformat" },
        ["Portrait"] = new[] { "portrait", "portrait", "Hochformat" },
        ["MonitorRotate"] = new[] { "Changer l'image de cet écran", "Change this monitor's wallpaper", "Bild dieses Bildschirms wechseln" },
        ["MonitorAllFolders"] = new[] { "Images de tous les dossiers", "Images from every folder", "Bilder aus allen Ordnern" },
        ["MonitorChosenFolders"] = new[] { "Seulement les dossiers cochés", "Only the checked folders", "Nur die markierten Ordner" },
        ["MonitorNext"] = new[] { "Changer cet écran", "Change this monitor", "Diesen Bildschirm wechseln" },
        ["MonitorsFoldersHint"] = new[] { "Les dossiers par écran servent quand chaque écran a sa propre image.", "Folders per monitor apply when each monitor has its own image.", "Ordner pro Bildschirm gelten, wenn jeder Bildschirm ein eigenes Bild hat." },
        ["MonitorsNone"] = new[] { "Aucun écran détecté.", "No monitor found.", "Kein Bildschirm gefunden." },

        // Rotation
        ["RotationTitle"] = new[] { "Quand changer", "When to change", "Wann wechseln" },
        ["ModeInterval"] = new[] { "À intervalle fixe", "At a fixed interval", "In festem Abstand" },
        ["ModeRandom"] = new[] { "Après un délai aléatoire", "After a random delay", "Nach zufälliger Wartezeit" },
        ["ModeOnDemand"] = new[] { "Seulement à la demande", "Only on demand", "Nur auf Anfrage" },
        ["Every"] = new[] { "Toutes les", "Every", "Alle" },
        ["Between"] = new[] { "Entre", "Between", "Zwischen" },
        ["And"] = new[] { "et", "and", "und" },
        ["UnitSeconds"] = new[] { "secondes", "seconds", "Sekunden" },
        ["UnitMinutes"] = new[] { "minutes", "minutes", "Minuten" },
        ["UnitHours"] = new[] { "heures", "hours", "Stunden" },
        ["UnitDays"] = new[] { "jours", "days", "Tage" },
        ["EventsTitle"] = new[] { "Changer aussi", "Also change", "Auch wechseln" },
        ["OnLogon"] = new[] { "À l'ouverture de session", "When I sign in", "Bei der Anmeldung" },
        ["OnUnlock"] = new[] { "Au déverrouillage", "When I unlock", "Beim Entsperren" },
        ["OnDisplayChange"] = new[] { "Quand un écran est branché, débranché ou change de taille", "When a monitor is plugged, unplugged or resized", "Wenn ein Bildschirm angeschlossen, getrennt oder geändert wird" },
        ["OnResume"] = new[] { "Au réveil de l'ordinateur", "When the computer wakes up", "Beim Aufwachen des Computers" },
        ["TimesOfDay"] = new[] { "À heure fixe", "At set times", "Zu festen Uhrzeiten" },
        ["TimesOfDayNone"] = new[] { "Aucune heure choisie.", "No time set.", "Keine Uhrzeit gewählt." },
        ["AddTime"] = new[] { "Ajouter cette heure", "Add this time", "Uhrzeit hinzufügen" },
        ["RemoveTime"] = new[] { "Retirer", "Remove", "Entfernen" },
        ["RestartTimer"] = new[] { "Un changement manuel relance le compte à rebours", "A change by hand restarts the countdown", "Ein manueller Wechsel startet den Countdown neu" },
        ["PauseRotation"] = new[] { "Mettre la rotation en pause", "Pause rotation", "Wechsel pausieren" },
        ["DisplayTitle"] = new[] { "Plusieurs écrans", "Several monitors", "Mehrere Bildschirme" },
        ["DisplayDifferent"] = new[] { "Une image différente par écran", "A different image on each monitor", "Ein anderes Bild pro Bildschirm" },
        ["DisplaySame"] = new[] { "La même image sur tous les écrans", "The same image on every monitor", "Dasselbe Bild auf allen Bildschirmen" },
        ["DisplaySpan"] = new[] { "Une seule image étendue sur tous les écrans", "One image stretched across all monitors", "Ein Bild über alle Bildschirme" },
        ["FitTitle"] = new[] { "Ajustement de l'image", "Image fit", "Bildanpassung" },
        ["FitFill"] = new[] { "Remplir", "Fill", "Ausfüllen" },
        ["FitFit"] = new[] { "Ajuster", "Fit", "Anpassen" },
        ["FitStretch"] = new[] { "Étirer", "Stretch", "Strecken" },
        ["FitCenter"] = new[] { "Centrer", "Center", "Zentrieren" },
        ["FitTile"] = new[] { "Mosaïque", "Tile", "Kacheln" },
        ["PickingTitle"] = new[] { "Choix des images", "How images are picked", "Bildauswahl" },
        ["PickingHint"] = new[] { "Au hasard, sans répéter les 50 dernières ; les favoris sortent trois fois plus souvent.", "At random, without repeating the last 50; favorites come up three times as often.", "Zufällig, ohne die letzten 50 zu wiederholen; Favoriten kommen dreimal so oft." },

        // Settings
        ["SettingsTitle"] = new[] { "Réglages", "Settings", "Einstellungen" },
        ["LanguageLabel"] = new[] { "Langue", "Language", "Sprache" },
        ["LanguageSystem"] = new[] { "Langue de Windows", "Windows language", "Windows-Sprache" },
        ["StartWithWindows"] = new[] { "Démarrer avec Windows", "Start with Windows", "Mit Windows starten" },
        ["StartWithWindowsHint"] = new[] { "Sampo s'ouvre discrètement dans la zone de notification.", "Sampo starts quietly in the notification area.", "Sampo startet unauffällig im Infobereich." },
        ["CloseHint"] = new[] { "Fermer la fenêtre laisse Sampo tourner dans la zone de notification. Pour l'arrêter, choisissez Quitter dans son menu.", "Closing the window keeps Sampo running in the notification area. To stop it, choose Quit in its menu.", "Das Schließen des Fensters lässt Sampo im Infobereich weiterlaufen. Zum Beenden wählen Sie Beenden in seinem Menü." },
        ["DataFolder"] = new[] { "Dossier des réglages", "Settings folder", "Einstellungsordner" },
        ["OpenDataFolder"] = new[] { "Ouvrir", "Open", "Öffnen" },
        ["About"] = new[] { "À propos", "About", "Über" },
        ["AboutText"] = new[] { "Sampo change vos fonds d'écran à partir de vos propres images. Logiciel libre sous licence WTFPL.", "Sampo changes your wallpapers from your own images. Free software under the WTFPL.", "Sampo wechselt Ihre Hintergrundbilder aus Ihren eigenen Bildern. Freie Software unter der WTFPL." },
        ["Version"] = new[] { "Version {0}", "Version {0}", "Version {0}" },

        // Problems
        ["ProblemNoImages"] = new[] { "Aucune image utilisable. Ajoutez un dossier ou réintégrez des images.", "No usable image. Add a folder or put images back in rotation.", "Kein verwendbares Bild. Fügen Sie einen Ordner hinzu oder nehmen Sie Bilder wieder auf." },
        ["ProblemRotationFailed"] = new[] { "Windows n'a pas pu changer le fond d'écran : {0}", "Windows could not change the wallpaper: {0}", "Windows konnte das Hintergrundbild nicht ändern: {0}" },
        ["ProblemLoadFailed"] = new[] { "Fichier illisible, valeurs par défaut utilisées : {0}", "File could not be read, defaults are used: {0}", "Datei nicht lesbar, Standardwerte werden verwendet: {0}" },
        ["ProblemSaveFailed"] = new[] { "Enregistrement impossible : {0}", "Could not save: {0}", "Speichern nicht möglich: {0}" },
        ["ProblemImageMissing"] = new[] { "Cette image n'existe plus : {0}", "This image no longer exists: {0}", "Dieses Bild existiert nicht mehr: {0}" },
        ["ProblemStartup"] = new[] { "Impossible de modifier le démarrage avec Windows : {0}", "Could not change starting with Windows: {0}", "Start mit Windows konnte nicht geändert werden: {0}" },
    };
}
