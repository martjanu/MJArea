# MJ Arena – App Store (iPhone / iPad) checklist

Ready in the project (2026-11-14), nothing shows yet on other platforms:
- iOS bundle id `com.mjgames.mjarena`, minimum iOS 15, full screen, landscape only (shared with Android), suspends in the background.
- **Sign in with Apple** (`AppleSignIn.cs` → `CloudSync.SignInWithApple` → Unity Authentication). On iPhone the
  sign-in button on the name screen and the ACCOUNT screen becomes "SIGN IN WITH APPLE" (the Google browser flow
  can't return to an iOS app, so Google is hidden there). Switched on by the `MJ_APPLE_SIGNIN` define.
- **Coin packs through the App Store**: the same `CoinStore` (Unity IAP 5), the same product ids.
- Account deletion, chat REPORT / BLOCK, privacy policy: shared with Android (Apple requires them too).
- `Editor/IosBuildSettings.cs`: writes `ITSAppUsesNonExemptEncryption = false` into Info.plist (no export
  compliance question on every upload).
- Company name stays `DefaultCompany` (PlayerPrefs live under it).

Not checked yet: the code inside `#if UNITY_IOS && MJ_APPLE_SIGNIN` (it compiles only with the plugin installed and
the iOS target) – build once and fix if the plugin's API changed.

## What you need
1. **Apple Developer Program**: 99 USD per year, <https://developer.apple.com/programs/enroll/> (identity check).
2. **A Mac** with Xcode (or a cloud build service: Unity Build Automation, Codemagic) – Unity on Windows exports
   the Xcode project, but only Xcode can build and upload it.

## Steps
1. **Apple Developer → Certificates, Identifiers & Profiles → Identifiers**: register the App ID
   `com.mjgames.mjarena`, tick **Sign in with Apple** and **In-App Purchase**.
2. **App Store Connect** (<https://appstoreconnect.apple.com>): New App → name MJ Arena, bundle id above.
   - Agreements, Tax and Banking: sign the Paid Apps agreement (needed to sell coin packs).
   - In-App Purchases → Consumable, the same ids as on Google Play:
     `com.mjgames.mjarena.coins500` (0.99 €), `com.mjgames.mjarena.coins1500` (2.99 €), `com.mjgames.mjarena.coins5000` (7.99 €).
   - App Privacy: same answers as Google's Data safety (name/user id, user content (chat), purchases; not used for tracking).
   - Age rating: in-app purchases, user-generated content (chat) with report/block.
3. **Unity**:
   - Package Manager → Add package from git URL:
     `https://github.com/lupidan/apple-signin-unity.git?path=Source` (Sign in with Apple Unity Plugin).
   - Player Settings → iOS → Scripting Define Symbols: add `MJ_APPLE_SIGNIN`.
   - Player Settings → iOS → Signing: your Team ID (from the Apple Developer account).
   - Build Profiles → iOS → Build → an Xcode project folder.
4. **Unity Dashboard → Player Authentication → Identity providers → Apple**: add the bundle id
   `com.mjgames.mjarena`.
5. **Xcode** (on the Mac): open the project → Signing & Capabilities → add **Sign in with Apple** and
   **In-App Purchase** (the plugin's post-process may already add the first) → Product → Archive → Distribute → App Store Connect.
6. **TestFlight**: add yourself and testers, install, test sign-in and a sandbox purchase (Settings → App Store → Sandbox account).
7. Submit for review (screenshots 6.7" and 5.5" iPhone, landscape allowed; review takes 1–3 days).
