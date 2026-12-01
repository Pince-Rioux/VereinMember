# DSGVO-/Security-Dokumentation: Code-Abgleich und offene Entscheidungen

**Status:** Entwurf zur Abgleichung — keine Rechtsfreigabe

Diese Datei ergänzt `DSGVO_SECURITY.md`. Bestehende Aussagen dort werden nicht durch diesen Abgleich automatisch bestätigt. Maßnahmen sind nur dann als umgesetzt anzusehen, wenn sie eindeutig durch Code oder Betriebsnachweis abgedeckt sind.

## Statuslegende

- **Im Code umgesetzt:** durch Repository-Code nachweisbar.
- **Betriebsabhängig:** vom Host, Betrieb oder Infrastruktur zu verifizieren.
- **Geplante oder teilweise Maßnahme:** noch nicht vollständig implementiert beziehungsweise nicht abschließend geprüft.
- **Ungeklärte Entscheidung:** rechtliche oder organisatorische Freigabe fehlt.

## Abgleich

| Thema | Aktueller Code-/Dokumentstand | Status |
|---|---|---|
| AES-256-GCM für IBAN/BIC | `AesEncryptionService` und Entity-Konvertierung verwenden AES-GCM mit 256-Bit-Schlüssel. Der Schlüssel muss als gültige Base64-32-Byte-Konfiguration bereitgestellt werden. | Im Code umgesetzt; Schlüsselverwaltung und Backup-Verfahren betriebsabhängig |
| Datenbankverschlüsselung (TDE) | Keine Repository-Konfiguration oder Nachweise für TDE sind enthalten. | Ungeklärt / betriebsabhängig |
| Datenbankverbindung | `Encrypt` und Zertifikatsprüfung sind nicht allein durch diese Dokumentation belegt. | Betriebsabhängig |
| HTTPS/HSTS | Web-Host kann HTTPS erzwingen; konkrete Konfiguration des Produktivhosts liegt außerhalb dieses Repositorys. | Betriebsabhängig |
| Rollen und Policies | Seiten tragen Autorisierungsattribute beziehungsweise Policies; konkrete Rollen und Zuordnungen müssen mit dem Host abgeglichen werden. | Im Code teilweise umgesetzt |
| CSRF | Details-Seite verwendet `ValidateAntiForgeryToken`; generelle Aussagen für alle POST-Endpunkte dürfen nicht pauschal als geprüft gelten. | Geplante oder teilweise Maßnahme |
| Auditlog | `AuditService` speichert Änderungen; die Erasure-Hilfe entfernt alte/neue Werte historischer Mitglied-Einträge. Es gibt kein dokumentierterweise vollständiges app-weites Pflichtschema für jede Mutation. | Im Code teilweise umgesetzt |
| Export | Einzelmitglied-Export für Admin/Editor ist implementiert und maskiert die IBAN. Kein eigenständiger DSGVO-Selbstbedienungsprozess ist nachgewiesen. | Im Code teilweise umgesetzt |
| Löschung | Erasure löscht persönliche Felder, entfernt Benutzer und Einladungen, redigiert Mitglied-Audit-Snapshots und blockiert in Teilen Löschungen bei aktiven Vormundschaften. | Im Code umgesetzt; Rechtsprüfung erforderlich |
| Purge | `Enabled=false`, `DryRun=true`, `RetentionYears=3` sind sichere technische Standards. Der tägliche Job löscht ehemalige Mitglieder erst bei aktiviertem Echtmodus. | Im Code umgesetzt; Aktivierung ungeklärte Entscheidung |
| Aufbewahrungsfristen | Die Dokumentation nennt pauschal drei Jahre. Es fehlen Freigaben je Datenkategorie nach steuer-, handels-, sozial- und vereinsrechtlicher Prüfung. | Ungeklärte Entscheidung |
| SEPA-Mandate | Modelle und Textversionen sind vorhanden. Dauer, Rechtsgrundlage und Textfreigabe sind nicht im Code festlegbar. | Ungeklärte Entscheidung |
| Prozessregister | Ein Muster ist dokumentiert, muss aber vom Verein vervollständigt und freigegeben werden. Platzhalter wie Vereinsname und Empfänger sind zu ersetzen. | Ungeklärte Entscheidung |
| Datenbreach-Alerting | Der Repository-Code belegt keinen automatischen Alarm ab fünf Fehlzugriffen oder Bulk-Exporten. | Nicht belegt / ungeklärt |
| Rate-Limiting | Kein bestätigter Nachweis für verbindliches Authentifizierungs-Rate-Limit liegt vor. | Nicht belegt / ungeklärt |
| Session Timeout | Der konkrete Wert hängt von der ASP.NET-Core-Identity-Konfiguration des Hosts ab. | Betriebsabhängig |
| Secure-Cookie-Konfiguration | Cookie-Eigenschaften müssen in der tatsächlichen Hostkonfiguration geprüft werden. | Betriebsabhängig |
| Backup und Restore | Verschlüsselte Datenbankbackups und eine re-Erasure-Prüfung nach Restore benötigen operative Verfahren und Nachweise. | Ungeklärte Entscheidung / betriebsabhängig |
| Penetrationstest | Kein Repository-Nachweis für einen Penetrationstest oder Abnahmebericht. | Nicht umgesetzt / ungeklärt |
| Dependency-Scanning | Package-Scans können CI-konfiguriert werden, sind aber keine rechtliche Freigabe. | Geplante Maßnahme |

## Konkret als ungeklärte Entscheidungen kennzeichnen

1. **Rechtsgrundlage:** Welche Rechtsgrundlage beziehungsweise Einwilligung gilt je Verarbeitung? Wird der Text von Vorstand oder Datenschutzberatung freigegeben?
2. **Aufbewahrungsfristen:** Werden aktive und ehemalige Mitglieder unterschiedlich behandelt? Welche Fristen gelten für Audit-, SEPA-, Steuer- und Nachweisunterlagen?
3. **SEPA-Text:** Sind Mandatsreferenz, Widerruf, Gläubiger-ID und Informiertheit des Vereins rechtlich freigegeben?
4. **Purge-Freigabe:** Wann darf `MembershipPurge:Enabled=true` gesetzt werden und wer bestätigt Dry-Run-Ergebnisse?
5. **Purge nach Wiederaktivierung:** Das Wiederaktivieren eines bereits gelöschten Mitglieds, der Umgang mit Papierunterlagen und externen Systemen brauchen einen festen Prozess.
6. **Backup-Legal-Hold:** Wie werden Löschungen auf Backups und langjährige Sicherungen angewendet beziehungsweise rechtlich begründet?
7. **Datenexport:** Wer darf Exporte auslösen, welche Daten müssen enthalten sein, und wie wird der Export geloggt?
8. **Betroffene Datenmodelle:** Sind Guardian-/Familienangaben Zusatzverarbeitung und benöteigen sie gesonderte Einwilligungs-, Löschungs- und Informationstexte?
9. **Verarbeitungsverzeichnis:** Verantwortlicher, Empfänger, Drittlandbezug, Löschkonzept, TOM und AVV sind vom Verein/Datenschutzberatung zu prüfen.
10. **Betriebskontrolle:** Hostbetreiber muss TDE, TLS, Backups, Schlüsselrotation, Alarmierung, Restore und Protokollzugriff nachweisen.

## Technische Freigabeschranke für Purge

Bis zur ausdrücklichen Freigabe gilt:

```ini
MembershipPurge:Enabled=false
MembershipPurge:DryRun=true
MembershipPurge:RetentionYears=3
```

Die Werte dürfen nicht als Bestätigung einer gesetzlichen Frist bezeichnet werden. Erst nach schriftlicher Entscheidung des Vereins beziehungsweise einer qualifizierten Datenschutzberatung dürfen Freigabe und aktive Löschung erfolgen.

## Aktualisierungshinweis für die bestehende Dokumentation

In `DSGVO_SECURITY.md` sollten folgende Formulierungen ersetzt oder relativiert werden:

- feste drei Jahre: als **technischer Test-/Standardwert**, nicht als bestätigte Rechtsfrist
- TDE/Always Encrypted/DB-TLS: als **Betriebsanforderung**, nicht als Repository-bestätigte Maßnahme
- CSRF, Anhänge und Benachrichtigungen: als **umgesetzt/teilweise/geplant**, entsprechend tatsächlichem Nachweis
- Datenbreach-Automatisierung: nur nennen, wenn Alarmierung und Runbook vorhanden sind
- Audit-Append-only: nur für die tatsächlich vorhandene Datenbank-/Anwendungslogik behaupten
- Export-SLA: nur für den real unterstützten Workflow und definierte Berechtigungsfälle behaupten
- Verarbeitungsverzeichnis: als Entwurf kennzeichnen und Vereinsdaten ergänzen

## Verbleibender Prüfnachweis

- Betriebsdokumentation und Host-Konfiguration
- schriftliche Datenschutz-/SEPA-Freigabe
- aktive Purge-Freigabe durch benannte Verantwortliche
- Staging-Prüfung von Export und Löschung
- Restore-/Erasure-Test mit dokumentierter Schlusskontrolle
- Abnahmebericht für Rollen, TLS, CSRF, Encryption-Key und Backupverfahren
