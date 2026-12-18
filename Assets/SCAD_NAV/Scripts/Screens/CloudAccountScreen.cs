using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SCADNav.Core;
using SCADNav.Managers;
using SCADNav.UI;

namespace SCADNav.UI.Screens
{
    /// <summary>Sign in or create an account to keep SCAD NAV data recoverable after reinstall.</summary>
    public class CloudAccountScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Account; } }

        TMP_InputField _email;
        TMP_InputField _password;
        TMP_InputField _phone;
        TMP_InputField _code;
        TMP_Text _message;
        RectTransform _list;
        ScrollRect _scroll;
        bool _emailMode = true;
        bool _lastSignedIn;
        bool _firstRun;
        string _notice;
        TextMeshProUGUI _headerTitle;
        GameObject _backButton;

        protected override void Build()
        {
            var header = BuildHeader("Account & backup", true, out _headerTitle);
            if (header.childCount > 0) _backButton = header.GetChild(0).gameObject;
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 24f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args)
        {
            _firstRun = args is bool && (bool)args;
            if (_headerTitle != null) _headerTitle.text = _firstRun ? "Sign in to SCAD NAV" : "Account & backup";
            if (_backButton != null) _backButton.SetActive(!_firstRun);
            _lastSignedIn = AppManager.CloudAccount != null && AppManager.CloudAccount.IsSignedIn;
            if (AppManager.CloudAccount != null) AppManager.CloudAccount.Changed += OnAccountChanged;
            Render();
            _scroll.verticalNormalizedPosition = 1f;
        }

        public override void OnHide()
        {
            if (AppManager.CloudAccount != null) AppManager.CloudAccount.Changed -= OnAccountChanged;
        }

        void OnAccountChanged()
        {
            bool signedIn = AppManager.CloudAccount != null && AppManager.CloudAccount.IsSignedIn;
            if (signedIn != _lastSignedIn)
            {
                _lastSignedIn = signedIn;
                _notice = null;
                Render();
            }
            else UpdateMessage();
        }

        void Render()
        {
            UIFactory.Clear(_list);
            _email = _password = _phone = _code = null;
            var service = AppManager.CloudAccount;

            var intro = UIFactory.Card(_list, "AccountIntro");
            intro.rectTransform.VStack(18f, UIFactory.Pad(36f, 34f, 32f, 32f));
            UIFactory.Text(intro.transform, _firstRun ? "Welcome to SCAD NAV" : "Keep your campus data with you", TextSize.Title, FontWeight.Bold);
            UIFactory.Text(intro.transform,
                _firstRun
                    ? "Sign in once to back up your favorites, recent destinations, search history and preferences. You can also continue as a guest."
                    : "Sign in to back up your favorites, recent destinations, search history and app preferences. Sign in again after reinstalling to restore them.",
                TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);

            _message = UIFactory.Text(_list, "", TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary);
            _message.Layout(96f);
            UpdateMessage();

            if (service != null && service.IsSignedIn)
            {
                BuildSignedIn(service);
                return;
            }

            var mode = UIFactory.Rect(_list, "SignInMethod");
            mode.HStack(18f);
            var emailTab = UIFactory.Button(mode, "Email", _emailMode ? ButtonStyle.Primary : ButtonStyle.Secondary,
                () => { _emailMode = true; _notice = null; Render(); }, "person", 104f);
            emailTab.Layout(104f, -1, 1);
            var phoneTab = UIFactory.Button(mode, "Phone", !_emailMode ? ButtonStyle.Primary : ButtonStyle.Secondary,
                () => { _emailMode = false; _notice = null; Render(); }, null, 104f);
            phoneTab.Layout(104f, -1, 1);

            if (_emailMode) BuildEmailForm();
            else BuildPhoneForm();

            if (_firstRun)
            {
                UIFactory.Text(_list, "No account yet? You can explore as a guest and sign in later from Settings.",
                    TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);
                UIFactory.Button(_list, "Continue as guest", ButtonStyle.Ghost, ContinueFirstRun, null, 116f);
            }

            if (!_firstRun)
            {
                var setup = UIFactory.Card(_list, "FirebaseSetup", ColorRole.Elevated, Metrics.CardRadius, false);
                setup.rectTransform.VStack(10f, UIFactory.Pad(30f, 30f, 24f, 24f));
                UIFactory.Text(setup.transform, "One-time project setup", TextSize.BodySmall, FontWeight.SemiBold);
                UIFactory.Text(setup.transform,
                    "The Firebase project owner must add google-services.json for edu.simats.scadnav, enable Email/Password and Phone sign-in, create Firestore, and publish the included account-only security rules. Phone sign-in also needs your Android signing SHA fingerprints.",
                    TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary);
            }
        }

        void BuildEmailForm()
        {
            var card = UIFactory.Card(_list, "EmailForm");
            card.rectTransform.VStack(22f, UIFactory.Pad(32f, 32f, 28f, 30f));
            UIFactory.Text(card.transform, "Email and password", TextSize.Body, FontWeight.SemiBold);
            _email = AddInput(card.transform, "Email address", TMP_InputField.ContentType.EmailAddress, "email");
            _password = AddInput(card.transform, "Password (6 characters or more)", TMP_InputField.ContentType.Password, "password");
            UIFactory.Button(card.transform, "Create account", ButtonStyle.Primary, CreateAccount, "person", 116f);
            UIFactory.Button(card.transform, "Sign in", ButtonStyle.Secondary, SignIn, "arrow_forward", 116f);
            UIFactory.Button(card.transform, "Forgot password?", ButtonStyle.Ghost, ResetPassword, "lock", 96f);
        }

        void BuildPhoneForm()
        {
            var card = UIFactory.Card(_list, "PhoneForm");
            card.rectTransform.VStack(22f, UIFactory.Pad(32f, 32f, 28f, 30f));
            UIFactory.Text(card.transform, "Phone number verification", TextSize.Body, FontWeight.SemiBold);
            _phone = AddInput(card.transform, "Phone with country code, e.g. +91…", TMP_InputField.ContentType.Standard, "phone_android");
            _phone.keyboardType = TouchScreenKeyboardType.PhonePad;
            UIFactory.Button(card.transform, "Send verification code", ButtonStyle.Primary, SendCode, "arrow_forward", 116f);
            _code = AddInput(card.transform, "SMS verification code", TMP_InputField.ContentType.IntegerNumber, "password");
            UIFactory.Button(card.transform, "Verify & sign in", ButtonStyle.Secondary, VerifyCode, "check_circle", 116f);
            UIFactory.Text(card.transform, "Firebase may send an SMS for verification; standard message rates may apply.",
                TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted);
        }

        void BuildSignedIn(CloudAccountService service)
        {
            var user = service.CurrentUser;
            var card = UIFactory.Card(_list, "SignedInAccount");
            card.rectTransform.VStack(16f, UIFactory.Pad(32f, 32f, 28f, 30f));
            UIFactory.Text(card.transform, "Signed in", TextSize.Title, FontWeight.Bold);
            UIFactory.Text(card.transform, user != null ? (user.Email ?? user.PhoneNumber ?? "SCAD NAV account") : "SCAD NAV account",
                TextSize.Body, FontWeight.Medium, ColorRole.Primary);
            UIFactory.Text(card.transform, "Your data is linked to this account. It can be restored after reinstalling when you sign in again.",
                TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Button(card.transform, "Sync backup now", ButtonStyle.Primary,
                () => service.SyncNow((ok, msg) => SetMessage(msg)), "refresh", 116f);
            if (_firstRun)
                UIFactory.Button(card.transform, "Continue to SCAD NAV", ButtonStyle.Secondary, ContinueFirstRun, "arrow_forward", 116f);
            UIFactory.Button(card.transform, "Sign out", ButtonStyle.Secondary, () =>
            {
                _notice = "Signed out. Your local data remains on this phone.";
                service.SignOut();
            }, "arrow_back", 116f);
        }

        TMP_InputField AddInput(Transform parent, string hint, TMP_InputField.ContentType contentType, string name)
        {
            var bg = UIFactory.RoundRect(parent, "Field_" + name, ColorRole.InputField, 32f);
            bg.raycastTarget = true;
            bg.Layout(112f);
            bg.gameObject.SetActive(false);
            var area = UIFactory.Rect(bg.transform, "TextArea").Fill(28f, 12f, 28f, 12f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = UIFactory.Text(area, hint, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextMuted, TextAlignmentOptions.MidlineLeft);
            placeholder.rectTransform.Fill();
            placeholder.SingleLine();
            placeholder.raycastTarget = false;
            var text = UIFactory.Text(area, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Fill();
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = Fonts.Get(FontWeight.Regular);
            input.pointSize = TextSize.BodySmall;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = contentType;
            input.interactable = true;
            input.shouldHideMobileInput = false;
            input.onFocusSelectAll = false;
            input.characterLimit = contentType == TMP_InputField.ContentType.Password ? 128 : 200;
            bg.gameObject.SetActive(true);
            return input;
        }

        void CreateAccount()
        {
            if (!ValidEmail()) return;
            if (_password.text.Length < 6) { SetMessage("Use a password with at least 6 characters."); return; }
            SetMessage("Creating your account…");
            AppManager.CloudAccount.CreateEmailAccount(_email.text, _password.text, OnAuthResult);
        }

        void SignIn()
        {
            if (!ValidEmail()) return;
            if (string.IsNullOrEmpty(_password.text)) { SetMessage("Enter your password."); return; }
            SetMessage("Signing in…");
            AppManager.CloudAccount.SignInEmail(_email.text, _password.text, OnAuthResult);
        }

        void ResetPassword()
        {
            if (!ValidEmail()) return;
            SetMessage("Sending password reset email…");
            AppManager.CloudAccount.SendPasswordReset(_email.text, (ok, msg) => SetMessage(msg));
        }

        void SendCode()
        {
            SetMessage("Requesting verification code…");
            AppManager.CloudAccount.StartPhoneVerification(_phone.text, (ok, msg) => SetMessage(msg));
        }

        void VerifyCode()
        {
            SetMessage("Verifying code…");
            AppManager.CloudAccount.VerifyPhoneCode(_code.text, OnAuthResult);
        }

        bool ValidEmail()
        {
            if (_email == null || string.IsNullOrWhiteSpace(_email.text) || !_email.text.Contains("@"))
            {
                SetMessage("Enter your email address first.");
                return false;
            }
            return true;
        }

        void OnAuthResult(bool success, string message)
        {
            _notice = message;
            if (success)
            {
                _lastSignedIn = AppManager.CloudAccount != null && AppManager.CloudAccount.IsSignedIn;
                if (_firstRun) { ContinueFirstRun(); return; }
            }
            UpdateMessage();
        }

        void ContinueFirstRun()
        {
            if (!_firstRun) return;
            AppManager.Settings.FirstRunLoginComplete = true;
            AppManager.Screens.SetRoot(ScreenId.Home);
        }

        void SetMessage(string message)
        {
            _notice = message;
            UpdateMessage();
        }

        void UpdateMessage()
        {
            if (_message == null) return;
            var status = AppManager.CloudAccount != null ? AppManager.CloudAccount.Status : "Account service is starting…";
            _message.text = string.IsNullOrEmpty(_notice) ? status : _notice;
        }
    }
}
