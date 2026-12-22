# Kata

Kata teaches you Indonesian from German, a few minutes a day: for you and the people you invite, on your phone or in any browser.

## What it does

- **570 starter words in 25 topics.** Greetings, family, food, travel, numbers and more, each with its German meaning.
- **Find a word fast.** Search in German or Indonesian, or pick a topic; on a wide screen a click on a word shows its details beside the list.
- **Hear it.** A speaker button says the word with your device's Indonesian voice, and tells you quietly when the device has none.
- **Known sources.** The words are licensed CC BY 4.0, and the page "Where the words come from" names the authors.
- **Share the app safely.** You invite people by a link; everyone signs in with a password and an authenticator app.
- **Today at a glance.** JulOS can show a small or wide widget with the words due today and your daily goal.
- **Use it like an app.** Install it on the home screen of your phone; it follows your light or dark setting and speaks German and English.

## Install

You need Docker with Compose. In the folder of this repository:

```bash
docker compose up -d --build
```

```bash
docker compose logs app
```

Open `http://localhost:8080`. At the first start the setup asks for the setup code from the log, then creates the first account
(password, authenticator app, recovery codes). There is nothing to configure in files: the settings live in the app.

For anything but this machine, put a reverse proxy with HTTPS in front and set its address in the app (Settings, Installation, trusted proxies).

**If nobody can sign in** (for example the hub took the administrator's role): create an empty file `emergency` in the data folder and restart the app, `docker compose exec app touch /data/emergency && docker compose restart app`. Read the emergency code in the log (`docker compose logs app`), open `/emergency` within 30 minutes and make a new administrator. The file is deleted at the start and the code works once.

**Update:** get the new version of the repository and run `docker compose up -d --build` again; the database is brought up to date at the start.

**Backup:** everything worth keeping is in two volumes, `db` (the database) and `data` (the server's key file). Back up both.

## More

- Working on Kata: [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)
- What changed in each version: [CHANGELOG.md](CHANGELOG.md)
- The rules of the app family: [base/RULES.md](base/RULES.md)
