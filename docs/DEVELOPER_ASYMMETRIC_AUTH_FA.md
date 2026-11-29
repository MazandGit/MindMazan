# مدل امنیتی احراز هویت نامتقارن توسعه‌دهنده

## تصمیم مصوب
مالک روش asymmetric را انتخاب کرده است. کلید خصوصی توسعه‌دهنده نباید به‌صورت متن ساده در SQLite، فایل تنظیمات یا Git ذخیره شود.

## پیشنهاد فنی
- RSA 3072-bit minimum.
- SHA-256 signature.
- Public key and fingerprint stored in DeveloperIdentity registry.
- Private key stored in Windows CryptoAPI/CSP user key container protected by Windows user profile.
- Random challenge (at least 32 bytes)، one-use and time-bound.
- Signature verification with stored public key.
- Password factor remains required.
- Audit event records key provision، challenge success/failure، rotation and recovery؛ never log key material.

## Windows 8.1
Use .NET Framework 4.8 APIs available on Windows 8.1. Avoid CNG-only features or new Windows 10 APIs unless capability is detected and fallback exists.

## Recovery limitation
A local key container is not automatically included in the SQLite backup. Database restore to a different Windows profile or PC can lose private-key access. Before production:
1. Implement encrypted recovery export with user-chosen strong passphrase.
2. Test import on a separate Windows profile/machine.
3. Implement controlled key rotation with a second trusted recovery authorization.
4. Record recovery fingerprint and revoke the previous public key.
5. Keep offline recovery media separately from application database backups.

## Prohibited
- Never commit private key، PFX، DPAPI blob، password، recovery passphrase or API secret.
- Never silently replace a missing private key if a public key record already exists.
- Never treat local key verification as proof of user presence if the Windows session is shared.
- Developer identity is not the same thing as an ordinary ADMIN role؛ role mapping and provisioning must be explicit.
