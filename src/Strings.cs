// UI strings (German / English) and persisted app settings.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows;

namespace GitUserSwitcher
{
    public static class L
    {
        public static string Lang = "de";

        // key -> { German, English }. Keys starting with "s." are also exposed to XAML as DynamicResource.
        static readonly Dictionary<string, string[]> S = new Dictionary<string, string[]>
        {
            // XAML
            { "s.active", new[] { "aktiv", "active" } },
            { "s.activate", new[] { "Aktivieren", "Activate" } },
            { "s.loginTip", new[] { "Anmelden / Login speichern", "Sign in / store login" } },
            { "s.login", new[] { "Anmelden", "Sign in" } },
            { "s.edit", new[] { "Bearbeiten", "Edit" } },
            { "s.delete", new[] { "Löschen", "Delete" } },
            { "s.minimize", new[] { "Minimieren", "Minimize" } },
            { "s.maximize", new[] { "Maximieren", "Maximize" } },
            { "s.close", new[] { "Schließen", "Close" } },
            { "s.heroKicker", new[] { "~/AKTIV", "~/ACTIVE" } },
            { "s.refresh", new[] { "Aktualisieren", "Refresh" } },
            { "s.add", new[] { "+ Hinzufügen", "+ Add" } },
            { "s.profilesKicker", new[] { "PROFILE", "PROFILES" } },
            { "s.profilesTitle", new[] { "Benutzer wechseln", "Switch user" } },
            { "s.emptyTitle", new[] { "Noch keine Profile", "No profiles yet" } },
            { "s.emptyText", new[] {
                "Lege mit „+ Hinzufügen“ deinen ersten Benutzer an –\nfür GitHub, GitLab, Bitbucket, Azure DevOps oder jeden anderen Git-Host.",
                "Use “+ Add” to create your first user –\nfor GitHub, GitLab, Bitbucket, Azure DevOps or any other Git host." } },
            { "s.fLabel", new[] { "Anzeigename (optional)", "Display name (optional)" } },
            { "s.fHost", new[] { "Git-Host", "Git host" } },
            { "s.fUser", new[] { "Benutzername beim Host", "Username on the host" } },
            { "s.fName", new[] { "Git-Name (user.name)", "Git name (user.name)" } },
            { "s.fEmail", new[] { "E-Mail (user.email)", "Email (user.email)" } },

            // General
            { "ok", new[] { "OK", "OK" } },
            { "cancel", new[] { "Abbrechen", "Cancel" } },
            { "save", new[] { "Speichern", "Save" } },
            { "later", new[] { "Später", "Later" } },
            { "k.error", new[] { "Fehler", "Error" } },
            { "k.login", new[] { "Login", "Sign-in" } },
            { "k.new", new[] { "Neu", "New" } },
            { "k.edit", new[] { "Bearbeiten", "Edit" } },
            { "k.delete", new[] { "Löschen", "Delete" } },
            { "err.gitMissing", new[] {
                "Git wurde nicht gefunden. Bitte Git für Windows installieren und in den PATH aufnehmen.",
                "Git was not found. Please install Git for Windows and add it to your PATH." } },
            { "err.timeout", new[] { "Zeitüberschreitung", "Timed out" } },
            { "err.gitConfig", new[] { "git config {0} fehlgeschlagen:\n{1}", "git config {0} failed:\n{1}" } },
            { "loadFailed", new[] { "Profile konnten nicht geladen werden", "Could not load profiles" } },
            { "saveFailed", new[] { "Speichern fehlgeschlagen", "Saving failed" } },
            { "activateFailed", new[] { "Aktivieren fehlgeschlagen", "Activation failed" } },

            // Cards & hero
            { "login.checking", new[] { "prüfe Login…", "checking login…" } },
            { "login.stored", new[] { "Login gespeichert", "login stored" } },
            { "login.none", new[] { "kein Login", "no login" } },
            { "hero.noMatch", new[] { "kein passendes Profil", "no matching profile" } },
            { "hero.unknown", new[] { "Unbekannt", "Unknown" } },
            { "hero.noName", new[] { "(kein user.name)", "(no user.name)" } },
            { "hero.noEmail", new[] { "keine E-Mail", "no email" } },
            { "hero.none", new[] { "Kein Benutzer", "No user" } },
            { "hero.notSet", new[] { "user.name und user.email sind global nicht gesetzt.", "user.name and user.email are not set globally." } },

            // Status line
            { "status.refreshed", new[] { "Aktualisiert.", "Refreshed." } },
            { "status.active", new[] { "✓ Aktiv: {0} ({1})", "✓ Active: {0} ({1})" } },
            { "status.added", new[] { "✓ Hinzugefügt: {0}", "✓ Added: {0}" } },
            { "status.saved", new[] { "✓ Gespeichert: {0}", "✓ Saved: {0}" } },
            { "status.reapplied", new[] { " (neu angewendet)", " (re-applied)" } },
            { "status.error", new[] { "Fehler: {0}", "Error: {0}" } },
            { "status.deleted", new[] { "✓ Gelöscht: {0}", "✓ Deleted: {0}" } },
            { "status.logoutFailed", new[] { "Login konnte nicht entfernt werden: {0}", "Could not remove login: {0}" } },
            { "status.loginStored", new[] { "✓ Login gespeichert: @{0} auf {1}", "✓ Login stored: @{0} on {1}" } },
            { "status.lang", new[] { "Sprache: Deutsch", "Language: English" } },

            // Activate
            { "activated.title", new[] { "{0} ist jetzt aktiv", "{0} is now active" } },
            { "activated.noLogin", new[] {
                "Für @{0} auf {1} ist noch kein Login gespeichert. Jetzt anmelden? Sonst wirst du beim nächsten push/pull danach gefragt.",
                "No login is stored yet for @{0} on {1}. Sign in now? Otherwise you will be asked on your next push/pull." } },
            { "signInNow", new[] { "Jetzt anmelden", "Sign in now" } },

            // Delete
            { "delete.title", new[] { "„{0}“ löschen?", "Delete “{0}”?" } },
            { "delete.text", new[] {
                "Das Profil wird aus der Liste entfernt. Deine aktuelle Git-Konfiguration bleibt unverändert.",
                "The profile will be removed from the list. Your current Git configuration stays unchanged." } },
            { "delete.alsoLogin", new[] {
                "Soll auch der gespeicherte Login für @{0} auf {1} entfernt werden?",
                "Also remove the stored login for @{0} on {1}?" } },
            { "delete.profileOnly", new[] { "Nur Profil", "Profile only" } },
            { "delete.all", new[] { "Profil + Login", "Profile + login" } },
            { "delete.btn", new[] { "Löschen", "Delete" } },

            // Sign-in
            { "relogin.title", new[] { "Erneut anmelden?", "Sign in again?" } },
            { "relogin.text", new[] {
                "Für @{0} auf {1} ist bereits ein Login gespeichert. Der alte Login wird verworfen und du meldest dich neu an.",
                "A login is already stored for @{0} on {1}. The old login will be discarded and you will sign in again." } },
            { "relogin.btn", new[] { "Neu anmelden", "Sign in again" } },
            { "busy.title", new[] { "Anmeldung bei {0}", "Signing in to {0}" } },
            { "busy.text", new[] {
                "Folge dem Anmeldefenster bzw. dem Browser, um dich als @{0} anzumelden.",
                "Follow the sign-in window or your browser to sign in as @{0}." } },
            { "login.incomplete", new[] { "Anmeldung nicht abgeschlossen", "Sign-in not completed" } },
            { "login.aborted", new[] { "Die Anmeldung wurde abgebrochen.", "The sign-in was cancelled." } },

            // Form
            { "form.addTitle", new[] { "Benutzer hinzufügen", "Add user" } },
            { "form.editTitle", new[] { "Benutzer bearbeiten", "Edit user" } },
            { "form.errHost", new[] { "Bitte einen gültigen Git-Host angeben (z. B. github.com).", "Please enter a valid Git host (e.g. github.com)." } },
            { "form.errUser", new[] { "Bitte den Benutzernamen beim Host angeben.", "Please enter your username on the host." } },
            { "form.errName", new[] { "Bitte einen Git-Namen angeben.", "Please enter a Git name." } },
            { "form.errEmail", new[] { "Bitte eine gültige E-Mail-Adresse angeben.", "Please enter a valid email address." } },
            { "form.errDup", new[] { "Es gibt bereits ein Profil für @{0} auf {1}.", "A profile for @{0} on {1} already exists." } },
        };

        public static string T(string key)
        {
            string[] v;
            if (!S.TryGetValue(key, out v)) return key;
            return Lang == "en" ? v[1] : v[0];
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        public static void ApplyTo(ResourceDictionary rd)
        {
            foreach (var kv in S)
                if (kv.Key.StartsWith("s.", StringComparison.Ordinal)) rd[kv.Key] = T(kv.Key);
        }

        public static string SystemDefault()
        {
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
        }
    }

    [DataContract]
    public class Settings
    {
        [DataMember(Order = 1)] public string Language { get; set; }

        static string FilePath { get { return Path.Combine(ProfileStore.Folder, "settings.json"); } }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var fs = File.OpenRead(FilePath))
                    {
                        var s = new DataContractJsonSerializer(typeof(Settings)).ReadObject(fs) as Settings;
                        if (s != null) return s;
                    }
            }
            catch { }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ProfileStore.Folder);
                using (var fs = File.Create(FilePath))
                    new DataContractJsonSerializer(typeof(Settings)).WriteObject(fs, this);
            }
            catch { }
        }
    }
}
