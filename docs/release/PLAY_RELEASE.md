# MJ Arena – Google Play release checklist

Done in the project (2026-11-14): Android app id `com.mjgames.mjarena`, IL2CPP, ARM64 + ARMv7, target API = latest installed, AAB build, landscape only, coin packs on Google Play Billing (Unity IAP 5.5, `CoinStore.cs`), account deletion in the game (Settings → Account → DELETE), chat REPORT / BLOCK, Google Play Games sign-in code (`PlayGamesSignIn.cs`, switched on by the `MJ_GPGS` define), privacy policy updated for Android (`docs/legal/PRIVACY_POLICY.md`: fill in [CONTACT EMAIL] and the date, publish it).

Note: the Unity **company name stays `DefaultCompany`** – PlayerPrefs (local progress, the logged-in session) are stored under it on Windows / WebGL / the editor; changing it makes every existing player's local save look empty. The developer name on Google Play is set in the Play Console, not here.

## 1. Unity (on this PC)
1. Unity Hub → Installs → 6000.3.4f1 → Add modules → **Android Build Support** (with OpenJDK and Android SDK & NDK Tools). It is not installed yet.
2. File → Build Profiles → Android → Switch Platform.
3. Player Settings → Publishing Settings → **Keystore Manager** → create a new keystore (keep the file and both passwords safe and backed up – without them you can never update the game). Turn on Play App Signing in the Play Console (recommended).
4. Version: Player Settings → Other → Version `1.0`, Bundle Version Code `1` (raise the code by 1 for every upload).
5. Build → `.aab`.

## 2. Google Play Console (you)
1. Create the developer account (25 USD, identity check). <https://play.google.com/console>
2. Create app → name **MJ Arena**, game, free (with in-app purchases).
3. **Closed test first:** new personal accounts must run a closed test with **at least 12 testers for 14 days** before production. Start it early.
4. Upload the `.aab` to the closed test track.
5. **In-app products** (Monetize → Products → In-app products), all consumable ("managed product"), active:
   - `com.mjgames.mjarena.coins500` – 500 coins – 0.99 €
   - `com.mjgames.mjarena.coins1500` – 1500 coins – 2.99 €
   - `com.mjgames.mjarena.coins5000` – 5000 coins – 7.99 €
   (A merchant / payments profile is needed to sell anything.)
6. **Receipt check (recommended):** Monetize setup → Licensing → copy the base64 public key; in Unity: Services → In-App Purchasing → Receipt Validation Obfuscator → paste it → Obfuscate. That creates `GooglePlayTangle`; `CoinStore` uses it automatically.
7. **App content:** privacy policy URL, ads = no, app access (accounts are optional), content rating questionnaire (online interaction + users can chat; in-app purchases), target audience (choose 13+: under-13 audiences bring the Families policy, hard with player chat), Data safety (see below), government apps = no, news = no.
8. **Store listing:** icon 512×512, feature graphic 1024×500, at least 2 phone screenshots (landscape), short + full description.

### Data safety answers
- Data collected: Personal info → name (nickname) and user IDs; App activity → in-app actions, other user-generated content (chat), Financial info → purchase history; App info and performance – no.
- Purpose: app functionality, account management. Not shared for ads. Encrypted in transit: yes. Users can request deletion: yes (in the game + email).
- Data is optional (guests play without an account), except purchase history when buying.

## 3. Google Play Games sign-in (after the app exists in the Play Console)
1. Play Console → Play Games Services → Setup → create the game project, add credentials: an **Android** OAuth client (package `com.mjgames.mjarena`, SHA-1 of the Play App Signing key **and** of the upload key) and a **Web** OAuth client.
2. Get the resources XML (Play Games Services → Configuration → Get resources).
3. Download the Google Play Games plugin for Unity (v11+) from <https://github.com/playgameservices/play-games-plugin-for-unity/releases>, import it, Window → Google Play Games → Setup → Android setup → paste the resources.
4. Player Settings → Android → Scripting Define Symbols: add `MJ_GPGS`.
5. Unity Dashboard → Player Authentication → Identity providers → **Google Play Games** → web client id + secret.
6. Test on a phone from the closed test (sign-in only works for builds from Play or signed with the registered keys).

## 4. Before going public
- Photon Fusion plan: switch the app from the free 20 CCU development plan to the **free 100 CCU launch plan** (one app; +100 CCU for 95 USD once / 12 months, up to 200). 1 CCU ≈ 20 daily players. <https://www.photonengine.com/fusion/pricing>
- Test on 2–3 real phones (low-end too): frame rate, phone notches (safe area), the keyboard in chat.
- Check purchases with a license tester account (Play Console → Settings → License testing).
