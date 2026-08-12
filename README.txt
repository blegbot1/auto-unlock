==================================================
  AutoUnlock - Steam Achievement Unlocker
  README (English / Русский)
==================================================

DOWNLOAD & RUN
--------------
- Download this repository as a ZIP (Code -> Download ZIP),
  extract it anywhere, open the extracted folder and double-click
  1-Run.exe. Steam must be running and logged in.

- Скачайте репозиторий ZIP (Code -> Download ZIP), распакуйте
  в любое место, зайдите в папку и нажмите 1-Run.exe.
  Steam должен быть запущен и выполнен вход.

ENGLISH
=======

1) Launch Steam and log in to your account.

2) Double-click the very first file in this folder:

        1-Run.exe     <-- just click it

   The "AutoUnlock" window opens with a blue ▶ button.
   That's the whole program. Everything after is automatic.

3) Done! When finished, you'll see "Готово! Все игры обработаны."
   (All games processed.)

Files
-----

  In this folder:
      1-Run.exe           <- RUN THIS ONLY

  bin\
      UnlockerGUI.exe     <- the nice window with the button (opened by 1-Run)
      AutoUnlock.exe      <- the working part, runs by itself
      SAM.API.dll         <- Steam library, do not delete
      unlock-all.cmd      <- console version (unlock everything)
      list-games.cmd      <- console version (list your games)

  source\
      UnlockerGUI.cs, AutoUnlock.cs, Launcher.cs, IconGen.cs
      unlocker.ico        <- app icon
      build.cmd           <- rebuild everything from source

Notes
-----

- Steam must be running during the unlock.
- Some games (e.g. Rust) have protected achievements that even the
  original SAM cannot unlock - they are skipped.
- If something crashes, gui_crash.log appears next to UnlockerGUI.exe.

==================================================

РУССКИЙ
=======

1) Запустите Steam и войдите в аккаунт.

2) Дважды нажмите на самый первый файл в этой папке:

        1-Run.exe     <-- просто нажмите на него

   Откроется окно «AutoUnlock» с синей кнопкой ▶ —
   это и есть вся программа. Дальше всё автоматически.

3) Готово! После завершения появится «Готово! Все игры обработаны.»

Файлы
-----

  В корне этой папки:
      1-Run.exe           <- ЗАПУСКАТЬ ТОЛЬКО ЭТО

  bin\
      UnlockerGUI.exe     <- красивое окно с кнопкой (открывает 1-Run)
      AutoUnlock.exe      <- рабочая часть, запускается сама
      SAM.API.dll         <- библиотека Steam, не удаляйте
      unlock-all.cmd      <- консольный вариант (разблокировать всё)
      list-games.cmd      <- консольный вариант (показать список игр)

  source\
      UnlockerGUI.cs, AutoUnlock.cs, Launcher.cs, IconGen.cs
      unlocker.ico        <- иконка приложения
      build.cmd           <- пересобрать всё из исходников

Замечания
---------

- Steam должен быть запущен во время разблокировки.
- У части игр (например Rust) есть защищённые достижения —
  их не открывает даже оригинальный SAM, они пропускаются.
- Если что-то падает, рядом с UnlockerGUI.exe появится gui_crash.log.

==================================================

LICENSE / CREDITS
-----------------
- This project's own code (UnlockerGUI.cs, AutoUnlock.cs, Launcher.cs,
  IconGen.cs) is MIT-licensed (see LICENSE.txt).
- bin/SAM.API.dll is from SteamAchievementManager by Rick (gibbed),
  licensed under GPL-2.0:
  https://github.com/gibbed/SteamAchievementManager
- The game list is downloaded at runtime from gib.me/sam/games.xml.
