# АКС_Матковський — Лабораторні роботи №1–4

Віконна програма для Windows з парольним захистом (Лаб. №1), **мандатним** (Лаб. №2), **дискреційним** (Лаб. №3)
і **рольовим** (Лаб. №4) розмежуванням доступу до ресурсів каталогу `Data`. Мова C#, платформа .NET 8,
вікна Windows Forms. Автор: Матковський Станіслав, група КСм-11.

## Що додано в лабораторній роботі №4

* **Рольова технологія** (RBAC) у «Адміністрування → Технологія розмежування доступу…». Монітор звернень при ній
  вирішує за ролями користувача; функції мандатної та дискреційної технологій вимикаються.
* **Ролі** (`Role`): назва, опис, **привілеї** на ресурси (`r`, `w`, `e`), **ієрархія** (роль успадковує привілеї
  інших ролей; цикли заборонені) і **обмеження доступу за часом** — коли роль активна (дні тижня + необов'язкові години).
* **Призначення ролей користувачам** (UA): у користувача може бути кілька ролей; він отримує об'єднання привілеїв
  ролей, **активних зараз** (сеанс). Поза часом дії роль і всі її привілеї (у т. ч. успадковані) не діють.
* Керує ролями лише адміністратор: створити / змінити / видалити роль, надати / відкликати привілей, призначити /
  зняти роль. Новий користувач без ролі й новий ресурс без привілеїв ролей недоступні; після додавання користувача
  програма одразу пропонує призначити йому ролі.
* Окрема база `Database\roles.json` (ролі + призначення).
* **Перевірка правил**: цілісність ролей, реальні спроби доступу, спроби в різні моменти часу для кожної ролі з
  обмеженням, захист ролей (не адміністратор, цикл в ієрархії, функції інших технологій).

### Спроєктовані ролі (файл `Schemes/RoleBasedScheme.cs`)

| Роль | Час дії | Document_1 | Document_2 | Sample_Program | Image.png | Document_3 |
|---|---|---|---|---|---|---|
| Оператор | Пн–Пт 08:00–18:00 | r, w | r | e | – | – |
| Дизайнер | Пн–Сб 09:00–20:00 | r | r, w | – | r, w | – |
| Керівник (успадковує Оператор і Дизайнер) | щодня 07:00–22:00 | + r, w | + r, w | + e | + r, w | r, w |

Ролі користувачів: Matkovskyi_1 — Керівник; Matkovskyi_2 — Оператор + Дизайнер; Matkovskyi_3 і Matkovskyi_5 — Оператор;
Matkovskyi_4 — Дизайнер. Застосувати: «Технологія розмежування доступу…» → «Рольове» →
«Адміністрування → Рольове розмежування доступу…» → «Застосувати спроєктовану схему ролей».

## Що додано в лабораторній роботі №3

* **Вибір технології розмежування доступу** — «Адміністрування → Технологія розмежування доступу…»: мандатне /
  дискреційне / рольове (рольове — Лаб. №4). Монітор звернень приймає рішення лише за правилами
  вибраної технології; функції мандатного розмежування (мітки, рівні) працюють лише при мандатній технології,
  функції дискреційного — лише при дискреційній (інакше — відмова із записом у журнал).
* **Матриця доступу**: рядки — користувачі (суб'єкти), стовпці — ресурси (об'єкти), у комірці — права
  `r` (перегляд), `w` (редагування і збереження), `e` (виконання) та **обмеження доступу за часом**
  (дні тижня + проміжок годин). Зберігається як списки доступу ресурсів (`Resource.Acl`) у `resources.json`.
* **Власник ресурсу** керує правами на свій файл («Ресурси → Права доступу до моїх ресурсів…»), адміністратор
  (привілейований суб'єкт) — правами на будь-який файл і призначає власників.
* Новий користувач і новий ресурс не мають прав, доки їх не надано; після додавання користувача програма
  одразу пропонує надати йому права.
* **Перевірка правил** для дискреційної моделі: цілісність матриці, реальні спроби доступу, спроби в різні
  моменти часу (всередині / до / після проміжку, у заборонений день), захист матриці від змін не власником.

### Спроєктована матриця доступу (файл `Schemes/DiscretionaryScheme.cs`)

| Суб'єкт \ об'єкт | Document_1 | Document_2 | Sample_Program | Image.png | Document_3 |
|---|---|---|---|---|---|
| Matkovskyi_1 (адмін) | r, w | r, w | e | r, w | r, w |
| Matkovskyi_2 | r, w | r, w (Т1) | e | r, w | r (Т1) |
| Matkovskyi_3 | r | r, w | e (Т1) | r (Т4) | – |
| Matkovskyi_4 | r, w | – | e | r, w (Т2) | r |
| Matkovskyi_5 | r, w (Т3) | r | – | r (Т1) | – |

Т1 — Пн–Пт 08:00–18:00, Т2 — щодня 10:00–16:00, Т3 — щодня 08:00–22:00, Т4 — Пн, Ср, Пт цілу добу (години необов'язкові). Власник `Image.png` — Matkovskyi_2,
решти — Matkovskyi_1. Застосувати: «Адміністрування → Технологія розмежування доступу…» → «Дискреційне» →
«Адміністрування → Дискреційне розмежування доступу…» → «Застосувати спроєктовану матрицю».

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

### Спроєктована схема (файл `Schemes/MandatoryScheme.cs`)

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
│       ├── resources.json         мітки, модель, технологія, матриця доступу [Лаб. №2–3]
│       ├── roles.json             ролі, привілеї ролей, призначення ролей     [Лаб. №4]
│       └── access_log.txt         журнал звернень               [Лаб. №2]
├── src/AdmKS.App/                 ВИХІДНИЙ КОД
│   ├── Program.cs                 точка входу
│   ├── AppInfo.cs                 дані про програму й автора
│   ├── AppPaths.cs                шляхи до баз, журналу, каталогу Data
│   ├── Models/                    опис даних: User, PasswordPolicy, SecurityLevel, Resource,
│   │                              AccessModelKind [Л2], AccessControlTechnology, DiscretionaryAccess [Л3],
│   │                              RoleBasedAccess [Л4]
│   ├── Schemes/                   спроєктовані схеми: MandatoryScheme [Л2], DiscretionaryScheme [Л3],
│   │                              RoleBasedScheme [Л4]; SchemeResources — 5 ресурсів і їхній порядок
│   ├── Security/
│   │   ├── Passwords/             хешування, перевірка складності, комбінації паролів [Л1]
│   │   └── Access/                AccessDecision (спільні результати рішень),
│   │                              MandatoryAccessPolicy [Л2], DiscretionaryAccessPolicy [Л3],
│   │                              RoleBasedAccessPolicy [Л4]
│   ├── Storage/                   users.json, resources.json, roles.json [Л4] (репозиторії)
│   ├── Services/
│   │   ├── OperationResult.cs     результат операції «вдалося / ні + текст»
│   │   ├── Users/                 UserService — вхід, паролі, користувачі [Л1]
│   │   ├── AccessControl/         монітор звернень: AccessControlService (ядро)
│   │   │                          + .Mandatory [Л2] + .Discretionary [Л3] + .RoleBased [Л4];
│   │   │                          AccessAuditLog (журнал)
│   │   └── Verification/          AccessVerifier (матриця, перевірка; ядро)
│   │                              + .Mandatory [Л2] + .Discretionary [Л3] + .RoleBased [Л4]
│   └── UI/                        вікна
│       ├── MainForm.cs            головне вікно й меню
│       ├── Common/                Dialogs — спільні діалоги, кольори, смуга-«гриф»;
│       │                          TimeRestrictionEditor — дні тижня + години [Л3–Л4]
│       ├── Auth/                  LoginForm, PasswordForm, CombinationsForm [Л1]
│       ├── Users/                 AdminForm, UsersForm [Л1]
│       ├── Resources/             ResourcesForm, TextEditorForm, ImageEditorForm [Л2–Л4]
│       ├── AccessControl/         AccessTechnologyForm [Л3], AccessMatrixForm [Л2–Л4]
│       ├── Mandatory/             MandatoryAdminForm [Л2]
│       ├── Discretionary/         DiscretionaryAdminForm, AclEntryDialog [Л3]
│       └── RoleBased/             RoleBasedAdminForm, RoleEditDialog, RolePermissionDialog,
│                                  UserRolesDialog [Л4]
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
| `Security/Access/MandatoryAccessPolicy.cs` | `Dominates()` і `Decide()` — рішення «дозволено / заборонено» з причиною. |
| `Storage/IResourceRepository.cs`, `Storage/JsonResourceRepository.cs` | Збереження міток ресурсів і виду моделі в `resources.json`. |
| `Services/AccessControl/AccessControlService.cs` (+ `.Mandatory.cs`) | Монітор звернень: призначення міток (лише адміністратор), реєстрація нових ресурсів, захищені операції `ReadText/WriteText/ReadImage/WriteImage/Execute`. |
| `Services/Verification/AccessVerifier.cs` (+ `.Mandatory.cs`) | Матриця доступу й автоматична перевірка коректності та дієвості правил. |
| `Services/AccessControl/AccessAuditLog.cs` | Журнал усіх звернень. |
| `Schemes/MandatoryScheme.cs` | Спроєктована схема (рівні користувачів і мітки ресурсів). |
| `UI/Resources/ResourcesForm.cs` | «Ресурси → Файли каталогу Data»: права поточного користувача, відкрити / виконати. |
| `UI/Resources/TextEditorForm.cs`, `UI/Resources/ImageEditorForm.cs` | Перегляд, редагування, збереження тексту / зображення з «грифом» мітки. |
| `UI/Mandatory/MandatoryAdminForm.cs` | Призначення рівнів доступу й міток, вибір моделі, додавання ресурсів, застосування схеми. |
| `UI/AccessControl/AccessMatrixForm.cs` | Матриця доступу, «Запустити перевірку», журнал звернень. |

Змінені файли: `User.cs` (поле `Clearance`), `AppPaths.cs`, `Program.cs`, `MainForm.cs` (меню «Ресурси», нові пункти
«Адміністрування», рівень доступу в рядку стану), `UsersForm.cs` / `AdminForm.cs` (колонка «Рівень доступу», рівень
для нового користувача), `Dialogs.cs` (вибір рівня, кольори, смуга-«гриф»).

## Нові файли (Лаб. №3)

| Файл | За що відповідає |
|---|---|
| `Models/AccessControlTechnology.cs` | Технології розмежування: мандатне / дискреційне / рольове. |
| `Models/DiscretionaryAccess.cs` | Права `r / w / e`, обмеження за часом `TimeRestriction`, комірка матриці `AclEntry`. |
| `Security/Access/DiscretionaryAccessPolicy.cs` | Рішення за матрицею доступу з урахуванням часу. |
| `Schemes/DiscretionaryScheme.cs` | Спроєктована матриця доступу й власники ресурсів. |
| `Services/AccessControl/AccessControlService.Discretionary.cs` | Надання / відкликання прав, власники, нові ресурси, застосування матриці. |
| `Services/Verification/AccessVerifier.Discretionary.cs` | Перевірки дискреційної моделі (у т. ч. обмежень за часом). |
| `UI/AccessControl/AccessTechnologyForm.cs` | Вікно вибору технології. |
| `UI/Discretionary/DiscretionaryAdminForm.cs` | Матриця доступу, списки доступу ресурсів, списки повноважень користувачів. |
| `UI/Discretionary/AclEntryDialog.cs` | Діалог прав (r / w / e + дні тижня і години). |

Змінені файли: `Resource.cs` (власник і список доступу), `IResourceRepository.cs` / `JsonResourceRepository.cs`
(технологія), `AccessControlService.cs` (вибір технології, рішення за вибраною технологією, мандатні функції лише при
мандатній технології), `AccessVerifier.cs`, `AccessAuditLog.cs`, `MainForm.cs`, `UsersForm.cs`, `ResourcesForm.cs`,
`AccessMatrixForm.cs` (стан матриці на будь-який момент часу), `Dialogs.cs`, редактори (смуга з правами).

Реорганізація коду: файли розкладено по підпапках (`Schemes/`, `Security/Passwords|Access/`,
`Services/Users|AccessControl|Verification/`, `UI/Auth|Users|Resources|AccessControl|Mandatory|Discretionary|Common/`);
спільні результати рішень (`AccessDecision`, `AccessRights`, `RightsDecision`) винесено в `Security/Access/AccessDecision.cs`;
мандатні частини монітора і перевірки — в `AccessControlService.Mandatory.cs` і `AccessVerifier.Mandatory.cs`.
Простори імен (namespaces) не змінювались.

## Нові файли (Лаб. №4)

| Файл | За що відповідає |
|---|---|
| `Models/RoleBasedAccess.cs` | Роль (`Role`), привілей ролі (`RolePermission`), призначення ролі (`RoleAssignment`). |
| `Schemes/RoleBasedScheme.cs` | Спроєктовані ролі, їхні привілеї, час дії, ієрархія і призначення користувачам. |
| `Schemes/SchemeResources.cs` | П'ять ресурсів спроєктованих схем і порядок їх показу в таблицях. |
| `Security/Access/RoleBasedAccessPolicy.cs` | Рішення за ролями: успадкування привілеїв, час дії ролі, об'єднання активних ролей. |
| `Storage/IRoleRepository.cs`, `Storage/JsonRoleRepository.cs` | Збереження ролей і призначень у `roles.json`. |
| `Services/AccessControl/AccessControlService.RoleBased.cs` | Створення / зміна / видалення ролей, привілеї ролей, призначення ролей, нові ресурси, схема. |
| `Services/Verification/AccessVerifier.RoleBased.cs` | Перевірки рольової моделі (цілісність, час дії ролей, захист ролей). |
| `UI/RoleBased/RoleBasedAdminForm.cs` | Ролі та їхні привілеї, матриця «ролі × ресурси», матриця «користувачі × ролі». |
| `UI/RoleBased/RoleEditDialog.cs` | Діалог ролі: назва, опис, успадковані ролі, час дії. |
| `UI/RoleBased/RolePermissionDialog.cs` | Діалог привілею ролі на ресурс (r / w / e). |
| `UI/RoleBased/UserRolesDialog.cs` | Діалог ролей користувача. |
| `UI/Common/TimeRestrictionEditor.cs` | Спільний елемент «обмеження за часом» (діалог прав Лаб. №3 і діалог ролі). |

Змінені файли: `AccessControlTechnology.cs` (рольова технологія реалізована), `AccessControlService.cs` (база ролей,
рішення за ролями), `AccessVerifier.cs` (групи перевірок рольової моделі), `AppPaths.cs` / `Program.cs` (`roles.json`),
`MainForm.cs` (пункт «Рольове розмежування доступу», ролі в рядку стану), `UsersForm.cs` (стовпець «Ролі доступу»,
ролі для нового користувача), `ResourcesForm.cs`, `AccessMatrixForm.cs`, `Dialogs.cs` (смуга рольового доступу),
`AclEntryDialog.cs` (спільний елемент часу), `DiscretionaryAccess.cs` (запис днів проміжками: «Пн–Сб»).

## Збірка та запуск

Потрібен [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet run --project src/AdmKS.App                    # запуск з вихідного коду
dotnet publish src/AdmKS.App -c Release -o App        # оновити готову програму в App
```
