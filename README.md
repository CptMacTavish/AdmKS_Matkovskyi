# АКС_Матковський — Лабораторні роботи №1–2

Віконна програма для Windows з парольним захистом (Лаб. №1) і **мандатним розмежуванням доступу** до ресурсів
каталогу `Data` (Лаб. №2). Мова C#, платформа .NET 8, вікна Windows Forms.
Автор: Матковський Станіслав, група КСм-11.

## Що додано в лабораторній роботі №2

* **Рівні секретності** (від найнижчого до найвищого): `Не таємно (0) < Таємно (1) < Цілком таємно (2) < Особливої важливості (3)`.
* Кожен **користувач** (суб'єкт) має **рівень доступу** (`User.Clearance`), кожен **ресурс** (об'єкт) — **мітку
  конфіденційності** (`Resource.Label`, база `Database\resources.json`).
* **Монітор звернень** `AccessControlService` перехоплює КОЖНЕ звернення до файлу (перегляд, збереження, виконання):
  перевіряє правила → записує в журнал → лише потім працює з файлом. При забороні — `AccessDeniedException`.
* **Правило** (ієрархічна модель): доступ дозволено, якщо `L(користувача) ≥ L(ресурсу)`. Дозволений доступ — **повний**:
  `.txt`/`.png` — перегляд, редагування, збереження; `.exe` — виконання. Є і неієрархічна модель (`L = L`).
* **Мітки призначає лише адміністратор**; новий користувач / новий файл без мітки не має доступу ні до чого
  (немає «непомічених» відкритих об'єктів).
* **Перевірка правил** `AccessVerifier`: матриця доступу та автоматичний тест — реальні спроби кожного користувача
  виконати кожну операцію над кожним ресурсом + перевірка цілісності й захисту міток.
* **Журнал звернень** `Database\access_log.txt`.

### Спроєктована схема (файл `MandatoryScheme.cs`)

| Користувач | Рівень доступу | | Ресурс | Мітка |
|---|---|---|---|---|
| Matkovskyi_1 (адмін) | Особливої важливості | | Document_3.txt | Особливої важливості |
| Matkovskyi_2 | Цілком таємно | | Image.png | Цілком таємно |
| Matkovskyi_3 | Таємно | | Document_2.txt | Таємно |
| Matkovskyi_4 | Таємно | | Sample_Program.exe | Таємно |
| Matkovskyi_5 | Не таємно | | Document_1.txt | Не таємно |

Застосувати схему: увійти адміністратором → «Адміністрування → Мандатне розмежування доступу…» →
«Застосувати спроєктовану схему». Після цього будь-яку мітку можна змінити окремо.

## Структура проєкту

```
AdmKS_matkovskyi/
├── Data/                          ресурси (об'єкти доступу)
│   ├── Document_1.txt, Document_2.txt, Document_3.txt
│   ├── Sample_Program.exe
│   └── Image.png
├── App/                           ГОТОВА ПРОГРАМА
│   ├── AdmKS_matkovskyi.exe       ← запускати цей файл
│   └── Database/
│       ├── users.json             користувачі (+ рівень доступу)
│       ├── resources.json         мітки ресурсів і вид моделі   [Лаб. №2]
│       └── access_log.txt         журнал звернень               [Лаб. №2]
├── src/AdmKS.App/                 ВИХІДНИЙ КОД
│   ├── Program.cs                 точка входу
│   ├── AppInfo.cs                 дані про програму й автора
│   ├── AppPaths.cs                шляхи до баз, журналу, каталогу Data
│   ├── MandatoryScheme.cs         спроєктована схема міток        [Лаб. №2]
│   ├── Models/                    User, PasswordPolicy,
│   │                              SecurityLevel, Resource, AccessModelKind   [Лаб. №2]
│   ├── Security/                  паролі + MandatoryAccessPolicy (правила)   [Лаб. №2]
│   ├── Storage/                   users.json + resources.json (IResourceRepository, JsonResourceRepository) [Лаб. №2]
│   ├── Services/                  UserService + AccessControlService (монітор звернень),
│   │                              AccessVerifier (перевірка), AccessAuditLog (журнал)  [Лаб. №2]
│   └── UI/                        вікна; нові: ResourcesForm, TextEditorForm, ImageEditorForm,
│                                  MandatoryAdminForm, AccessMatrixForm   [Лаб. №2]
├── AdmKS_matkovskyi.sln
└── README.md
```

Кожен файл коду починається з коментаря, у якому написано, за що він відповідає; кожна нова функція має коментар.

### Як шари залежать один від одного

```
UI (вікна) ──► AccessControlService (монітор звернень) ──► MandatoryAccessPolicy (правила)
   │                    │        │         │
   │                    ▼        ▼         ▼
   │             users.json  resources.json  access_log.txt     ──► файли каталогу Data
   └──► UserService (паролі, вхід)            AccessVerifier ──► AccessControlService
```

Вікна не відкривають файли Data напряму — лише через монітор звернень, тому обійти правила неможливо.

## Нові файли (Лаб. №2)

| Файл | За що відповідає |
|---|---|
| `Models/SecurityLevel.cs` | 4 рівні секретності та їхні назви. |
| `Models/Resource.cs` | Ресурс: ім'я файлу, тип (текст / зображення / .exe), мітка; операції доступу; що входить у «повний доступ». |
| `Models/AccessModelKind.cs` | Ієрархічна / неієрархічна модель. |
| `Security/MandatoryAccessPolicy.cs` | `Dominates()` і `Decide()` — рішення «дозволено / заборонено» з причиною. |
| `Storage/IResourceRepository.cs`, `Storage/JsonResourceRepository.cs` | Збереження міток ресурсів і виду моделі в `resources.json`. |
| `Services/AccessControlService.cs` | Монітор звернень: призначення міток (лише адміністратор), реєстрація нових ресурсів, захищені операції `ReadText/WriteText/ReadImage/WriteImage/Execute`. |
| `Services/AccessVerifier.cs` | Матриця доступу й автоматична перевірка коректності та дієвості правил. |
| `Services/AccessAuditLog.cs` | Журнал усіх звернень. |
| `MandatoryScheme.cs` | Спроєктована схема (рівні користувачів і мітки ресурсів). |
| `UI/ResourcesForm.cs` | «Ресурси → Файли каталогу Data»: права поточного користувача, відкрити / виконати. |
| `UI/TextEditorForm.cs`, `UI/ImageEditorForm.cs` | Перегляд, редагування, збереження тексту / зображення з «грифом» мітки. |
| `UI/MandatoryAdminForm.cs` | Призначення рівнів доступу й міток, вибір моделі, додавання ресурсів, застосування схеми. |
| `UI/AccessMatrixForm.cs` | Матриця доступу, «Запустити перевірку», журнал звернень. |

Змінені файли: `User.cs` (поле `Clearance`), `AppPaths.cs`, `Program.cs`, `MainForm.cs` (меню «Ресурси», нові пункти
«Адміністрування», рівень доступу в рядку стану), `UsersForm.cs` / `AdminForm.cs` (колонка «Рівень доступу», рівень
для нового користувача), `Dialogs.cs` (вибір рівня, кольори, смуга-«гриф»).

## Збірка та запуск

Потрібен [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet run --project src/AdmKS.App                    # запуск з вихідного коду
dotnet publish src/AdmKS.App -c Release -o App        # оновити готову програму в App
```
