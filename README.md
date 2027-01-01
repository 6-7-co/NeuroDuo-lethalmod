# NeuroDuo для Lethal Company

**Koryaga x Mrogurchik515**

Общий проект костюмов на стойке More Suits. [Инструкции помощникам](AGENTS.md) · [Распределение задач](TASKS.md)

Каждый открывает свой клон этой папки в Codex. Первая команда для Чапика Коряги — «Прочитай AGENTS.md и TASKS.md, возьми art/camila, работай в своей ветке и подготовь PR». Перед следующим сеансом проверь изменения на GitHub.

## Карта проекта

- [Задача по Camila](https://github.com/6-7-co/NeuroDuo-lethalmod/issues/1) и [исходник](Art/Characters/Camila). Художнику достаточно этой папки и Blender.
- [Plugin.cs](Source/NeuroWardrobe/Plugin.cs) подключает модуль при загрузке сцены. [HemDriver.cs](Source/NeuroWardrobe/HemDriver.cs) меняет посадку одежды двух моделей Koryaga после обновления позы.
- [Tests/Suit](Tests/Suit) содержит проверки в изолированной копии игры. Тестовый плагин в ZIP не входит.
- [Plush.cs](Source/NeuroWardrobe/Plush.cs) регистрирует черепаху через LethalLib. [Внешний вид](Art/Plush/Toy.png) и [генератор Blender](Art/Blender/vedal.py).
- [Установка и авторство](Packaging/README.md). Папка Release создаётся локально.

## Сборка для Windows

Нужны PowerShell 7.2+, .NET SDK 8.0.425 или более свежий патч 8.0.4xx и Steam-версия Lethal Company v81 (сборка 22825947). Путь к игре определяется автоматически или задаётся через NEURO_GAME. Контрольные суммы в Build/Dependencies.lock.json.

Установи в Thunderstore Mod Manager версии из [manifest.json](Packaging/manifest.json) и Koryaga-NeuroDuo 1.2.0 в отдельном профиле для разработки. Сборка читает кэш Thunderstore. Если он перенесён, задай NEURO_CACHE до каталога cache. NEURO_DUO_DIR может указывать на распакованный исходный пакет 1.2.0 с icon.png. Оригинальные DLL и текстуры в Git не хранятся.

```powershell
pwsh -NoProfile -File Build/Package.ps1
pwsh -NoProfile -File Build/Check.ps1 -Hem
pwsh -NoProfile -File Build/Check.ps1
```

Первая команда собирает ZIP и сверяет каждый файл. Вторая проверяет сетки юбки, тела, низа и верха в 229 позах на модель. Третья запускает хост и клиента на 127.0.0.1. Проверяет обе формы, списки лома, сетевое появление игрушки, подбор хостом и выброс. Закрой игру перед тестами. Первый запуск создаёт копию игры в .local/E0 и загружает недостающие зависимости. Отчёты лежат в .local/E0/fit-*.log и .local/runs/. Предыдущие сборки и фотографии для работы не нужны.

## Обновление Vedal987

Готовые файлы в Art/Plush собираются без Blender. После изменения генератора запускай его в отдельном процессе командой `blender --background --factory-startup --python Art/Blender/vedal.py`. Скрипт создаёт новую сцену и пишет результат в .local/plush. Сверь Plush.png и Shell.png, затем перенеси Vedal987.mesh, Terry.png и Toy.png в Art/Plush. Повтори сетевой тест.
