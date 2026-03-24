# Imgo — Подготовка к публикации на GitHub

Пошаговый чеклист для подготовки проекта к публичному open-source репозиторию.

---

## Фаза 1: Критичные задачи (без них нельзя публиковать)

### 1.1 Добавить `.gitignore` ✅
- [x] Создать `.gitignore` в корне проекта
- [x] Исключить: `bin/`, `obj/`, `.vs/`, `*.user`, `*.suo`
- [x] Исключить папку `src/ffmpeg-2026-03-09-git-*` (полный дистрибутив FFmpeg ~100MB)
- [x] Исключить логи и временные файлы

### 1.2 Добавить LICENSE ✅
- [x] Выбрать лицензию → **AGPL-3.0** (требуется из-за MuPDF.NET AGPL и FFmpeg GPLv3)
- [x] Создать файл `LICENSE` в корне
- [x] Учесть лицензии зависимостей:
  - FFmpeg — **GPLv3** ✅ (совместимо с AGPL-3.0)
  - BrokenEvent.LibIcns — **MIT** ✅ (совместимо)
  - Magick.NET — **Apache 2.0** ✅ (совместимо)
  - MuPDF.NET — **AGPL** ✅ (проект тоже AGPL — полная совместимость)

### 1.3 Убрать отладочный код из `MainWindow.xaml.cs` ✅
- [x] Удалить `DebugLogPath` и метод `Log()` (строки 59–68)
- [x] Удалить или упростить `Log(...)` вызовы из обработчиков ComboBox (строки 154–213)
- [x] Оставить только production-ready обработчики

### 1.4 Удалить неиспользуемые FFmpeg файлы ✅
- [x] Удалить `src/ffmpeg-2026-03-09-git-9b7439c31b-essentials_build/` (полный дистрибутив, не используется кодом)
- [x] Удалить `Resources/FFmpeg/ffplay.exe` (103 MB, не вшивается и не используется)
- [x] `Resources/FFmpeg/ffmpeg.exe` и `ffprobe.exe` остаются (EmbeddedResource в csproj)

### 1.5 Убрать внутренние документы разработки из корня ✅
- [x] Удалить `PLAN.md` (35KB)
- [x] Удалить `settings-window.md` (41KB)
- [x] Удалить `color-tokens.json`
- [x] Удалить `implementation_plan.md`

---

## Фаза 2: README и документация

### 2.1 Переписать README для GitHub ✅
- [x] Написать краткий английский README (user-first: простое описание → установка → форматы → фичи → для разработчиков)
- [x] Добавить таблицу форматов, инструкцию Build & Run, структуру проекта
- [x] Добавить секцию License с таблицей Third-Party Licenses
- [ ] TODO: добавить скриншоты когда будут готовы (заглушка в README уже есть)

### 2.2 Добавить CONTRIBUTING.md (опционально)
- [ ] Описать как контрибьютить (fork, PR, code style)
- [ ] Указать что проект на C# / WPF / .NET 9

---

## Фаза 3: Рефакторинг кода

### 3.1 Разбить `MainViewModel.cs` (1400 строк)
- [ ] Вынести создание настроек в `SettingsFactory.cs` или `SettingsBuilder.cs`
- [ ] Вынести `ProcessAsync` логику в отдельный `ProcessingService.cs`
- [ ] Вынести Import/Export настроек в `SettingsMapper.cs`
- [ ] Вынести `GetImageSettings()`, `GetVideoSettings()`, `GetPdfSettings()` в фабрику
- [ ] Целевой размер MainViewModel — 300–500 строк

### 3.2 Устранить дублирование CRF-маппинга
- [ ] Создать `CrfMapper.cs` в `Models/` или `Helpers/`
- [ ] Перенести формулу `CRF = 51 - ((quality-10)/90 * 33)` туда
- [ ] Использовать в `VideoOptimizerService` и `VideoConverterService`

### 3.3 Устранить дублирование quantize-формулы
- [ ] Вынести `colors = 64 + (quality - 10) * 192 / 85` в helper-метод
- [ ] Использовать в `ImageOptimizerService` (5 мест: PNG, BMP, TGA, TIFF, GIF/APNG)

### 3.4 Вынести `ConversionSettings` из `IImageConverter.cs`
- [ ] Переместить класс `ConversionSettings` в `Models/ConversionSettings.cs`
- [ ] Один файл — один тип

### 3.5 Добавить интерфейсы для PDF-сервисов
- [ ] Создать `IPdfOptimizer.cs` и `IPdfConverter.cs`
- [ ] Обновить DI-регистрацию в `App.xaml.cs`
- [ ] Обновить зависимости в `MainViewModel`

### 3.6 Перевести UI-строки на английский
- [ ] `SupportedFilesFilter` — перевести "Поддерживаемые форматы" → "Supported formats"
- [ ] `OpenFileDialog.Title` — "Выберите файлы" → "Select files"
- [ ] Проверить все комментарии в коде — перевести на английский

---

## Фаза 4: Инфраструктура GitHub

### 4.1 Инициализировать git-репозиторий
- [ ] `git init` в корне проекта
- [ ] Убедиться что `.gitignore` работает корректно
- [ ] `git add .` — проверить что не попали бинарники и внутренние доки

### 4.2 Создать репозиторий на GitHub
- [ ] Создать публичный репозиторий `Imgo` на GitHub
- [ ] Добавить описание: "Native Windows app for image, video, and document compression & conversion"
- [ ] Добавить topics: `wpf`, `csharp`, `dotnet`, `image-compression`, `video-compression`, `image-converter`

### 4.3 Первый коммит и push
- [ ] `git add .`
- [ ] `git commit -m "Initial public release"`
- [ ] `git remote add origin https://github.com/<username>/Imgo.git`
- [ ] `git push -u origin main`

### 4.4 GitHub Release (опционально)
- [ ] Собрать `dotnet publish -c Release`
- [ ] Создать Release на GitHub с бинарниками (.exe + зависимости)
- [ ] Приложить инсталлятор (если есть `Imgo.iss` — Inno Setup)

---

## Порядок выполнения

```
Фаза 1 (критично)  →  Фаза 2 (README)  →  Фаза 3 (рефакторинг)  →  Фаза 4 (GitHub)
      1–2 часа            1 час               2–4 часа                  30 мин
```

> **Минимум для публикации**: Фазы 1 + 2 + 4. Фаза 3 (рефакторинг) можно делать уже после публикации, итеративно.
