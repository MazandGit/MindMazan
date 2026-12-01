# شواهد Build و Installer

- Workflow: Package Foundation Installer
- Run number: 25
- Run ID: 46274481586
- Commit: 4810771b814247c74be73670ae7d4bc965b0de25
- Runner: Windows Server 2022
- Domain tests: 9 passed, 0 failed, 0 skipped
- WPF x64 Build: succeeded
- Inno Setup compile: succeeded
- Artifact: mazandasht-foundation-installer-x64
- Artifact ID: 15315572633
- Artifact size: 124,471,918 bytes
- Retention expires: 2027-02-27
- Installer SHA-256: 42E1C90197FB359FDB811C9E377A38ABDF414100BBD4FA38F5A923F5BC3FC2E3
- Artifact ZIP SHA-256: 39c71f4a4a9363a2702e78d1447f2c62575287ed7d2ecd434cc397b6905090de
- .NET Framework 4.8 offline installer SHA-256: 0A3A390C47E639D0F7FC65B21195FEE6B7F65B066F80F70C60FAB191D14B7E40

## Download
https://github.com/MazandGit/Mazandasht/actions/runs/46274481586/artifacts/15315572633

## Scope
This is a Foundation Alpha installer. It is not the final accounting/sorting product. It has not been installed or executed on a real Windows 8.1 x64 machine. Windows Server 2022 CI success is only evidence of restore, test, compile and packaging.

---

## شاخه `feature/executive-command-center` — اجرای ۱ دسامبر ۲۰۲۶

- Commit tested: `cae45211f8d8c7a986b798fee9154265b44ecdf6`
- Workflow: GitHub Actions `46588586740`
- Job: `build-and-test` — **success**
- Restore: success
- Test domain library: success
- Build desktop x64: success
- Upload desktop build artifact: success

این نتیجه، موفقیت تست‌های کتابخانه Domain و کامپایل نسخه دسکتاپ x64 را ثابت می‌کند؛ به‌تنهایی تست پذیرش میدانی روی داده واقعی، چاپگر واقعی، تلویزیون 4K یا عملیات حسابداری دوبل‌انتری را ثابت نمی‌کند.
## Final code verification — ۱ دسامبر ۲۰۲۶

- Commit tested: `37835a7ba7ea244c083a56f48d3e0f12e79db9c5`
- GitHub Actions run: `46590039968` — success
- Restore, Domain library tests, Desktop x64 build and artifact upload: all successful.
- This validates compilation and the current automated test suite, not a live operational acceptance test against the customer's production database or printer.
