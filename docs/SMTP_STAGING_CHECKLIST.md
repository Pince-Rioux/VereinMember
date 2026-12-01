# SMTP/TLS-Staging-Checkliste

Diese Checkliste dokumentiert die Prüfung des SMTP-Transports in einer Staging-Umgebung. Sie ersetzt keine Produktivfreigabe und darf keine Zugangsdaten oder Servergeheimnisse enthalten.

## Voraussetzungen

- Staging verwendet die gleiche TLS- und Mailkonfiguration wie geplant in Produktion.
- `MembershipMail:Mode` ist explizit auf `Smtp` gesetzt.
- `MembershipMail:Smtp:Security` ist auf `StartTls` oder `SslOnConnect` gesetzt.
- `MembershipMail:Smtp:AllowInsecure` ist `false`.
- `MembershipMail:Smtp:VerifyServerCertificate` ist `true`.
- Ein dedizierter Testempfänger und ein beschränkter Test-Mailaccount sind verfügbar.
- Die Anwendung schreibt keine SMTP-Anmeldedaten in Logs oder Testnachweise.

## Konfigurationsprüfung

- [ ] SMTP-Server und Port sind korrekt konfiguriert.
- [ ] Benutzername und Passwort werden ausschließlich über geschützte Umgebungsvariablen oder Secrets bereitgestellt.
- [ ] Der Mail-Modus ist nicht leer oder auf einen unbekannten Wert gesetzt.
- [ ] Start beim Einsatz von TLS deaktiviert, fehlendem Zertifikatsnachweis oder unbekannter Security-Einstellung schlägt kontrolliert fehl.
- [ ] Der selbstsignierte oder nicht vertrauenswürdige Testfall wird abgelehnt; kein `AllowInsecure=true` als Dauerlösung.
- [ ] Der erwartete TLS-Modus wird in den Laufzeitlogs sichtbar, ohne sensible Parameter preiszugeben.

## Echte Zustellungsprüfung

- [ ] Einladung wird an den vorgesehenen Testempfänger gesendet.
- [ ] Der Empfänger erhält eine einzelne, lesbare und korrekt formatierte Nachricht.
- [ ] Absenderadresse, Betreff, Aktivierungslink und HTTPS-Ziel sind korrekt.
- [ ] Aktivierungslink funktioniert einmalig und läuft nach dessen Ablauf beziehungsweise Verwendung ab.
- [ ] Die Nachricht erscheint als `Reply-To`/Absender gemäß konfigurierter Standardadresse.
- [ ] Kein Mitglied wird fälschlich als aktiviert oder eingeladen bestätigt, wenn die Zustellung nicht verifiziert ist.

## Negative Tests

- [ ] Falscher SMTP-Host endet in einem kontrollierten Mailfehler.
- [ ] Falsche Zugangsdaten führen zu einer kontrollierten Fehlermeldung.
- [ ] Unzureichendes TLS oder abgelaufenes Zertifikat führt zu einem Fehler und nicht zu einem unsicheren Fallback.
- [ ] Unterbrochene Verbindung vor `DATA` wird nicht als erfolgreiche Zustellung gemeldet.
- [ ] Unterbrochene Verbindung nach `DATA` wird als unbestätigte Zustellung behandelt.
- [ ] Der Familie-Mehrempfängerfall setzt andere Zustellungen trotz eines individuellen Fehlers fort.

## Automatisierte Tests

Folgende Testklassen beziehungsweise Fälle sollen vor dem Staging-Test bestehen:

- `MailHardeningTests.MailMode_MustBeExplicitAndRecognized`
- `MailHardeningTests.Smtp_RejectsInsecureOrUnknownSettings`
- `MailHardeningTests.Smtp_AllowsRequiredVerifiedTls`
- `MailHardeningTests.LoopbackSmtp_WithoutStartTls_FailsClosed_OrReportsAmbiguousData`
- `MailHardeningTests.ExplicitLogMode_DoesNotClaimDelivery`

## Abnahmeprotokoll

| Prüfung | Ergebnis | Datum | Tester | Hinweis |
|---|---|---|---|---|
| TLS-Modus | | | | |
| Zertifikatsprüfung | | | | |
| Einladung zugestellt | | | | |
| Aktivierungslink geprüft | | | | |
| Fehlerpfad geprüft | | | | |
| Unbestätigte Zustellung geprüft | | | | |

## Freigabekriterien

- Alle Positiv- und Negativtests sind bestanden.
- Keine SMTP-Geheimnisse stehen in Repository, Logs oder Screenshot-Nachweisen.
- Die Produktivkonfiguration verwendet weiterhin verpflichtendes, verifiziertes TLS.
- Der verantwortliche Betreiber dokumentiert Datum und Ergebnis des Staging-Tests.
