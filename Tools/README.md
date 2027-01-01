# Збирання версій без Unity

Нову версію можна зібрати без Unity. Для цього беруть гру з попереднього архіву в `Downloads/`, вставляють у неї новий `Assembly-CSharp.dll` і змінені ресурси. Так збираються всі версії від beta 1.0.

## Підготовка (Linux)

```bash
sudo apt-get install -y mono-complete zip unzip
```

```bash
pip install UnityPy pillow numpy
```

Для моделей із Blender потрібен Python 3.13:

```bash
pip install bpy==5.3.1
```

## Тести

```bash
Tests/run.sh
```

Без аргументів скрипт запускає всі 10 наборів. Можна вказати окремі, наприклад `Tests/run.sh HarbourTests`. На Windows є `Tests/Run.ps1`.

## Нова версія X.Y

1. Зробіть зміни в коді й ресурсах. Запустіть тести.
2. У README:
   - додайте розділ «Нове в alpha X.Y» (або beta, якщо змінюєте стадію на beta);
   - направте посилання на завантаження на `alpha-X.Y`, а розміри запишіть як `ZIPSIZE МіБ` і `EXESIZE МіБ`;
   - додайте попередню версію до списку попередніх.
3. Запустіть збірку, перелічивши нові або змінені ресурси з `Assets/FoE/Resources` без розширення:

   ```bash
   Tools/release.sh 1.1 Mill MillSkin
   ```

   Стадія (`alpha` або `beta`) береться з попередньої версії. Щоб змінити її, вкажіть стадію першим аргументом: `Tools/release.sh alpha 1.0 Frigate FrigateSkin`.

   Скрипт робить таке:
   - оновлює номер версії в `Downloads/Launcher.cs`, `Assets/Editor/EmpiresBuild.cs` і `Hud.cs`;
   - компілює DLL;
   - вставляє ресурси (`Icons.bytes` щоразу);
   - пакує `Downloads/TheFallOfEmpires-<стадія>-X.Y-Windows.zip` і `.exe`;
   - вписує розміри в README;
   - перевіряє, що EXE і ZIP містять саме цю збірку.

Обмеження: шейдери так змінити не можна. У збірці є лише `Craft`, `Grove`, `Uniform`, `ValleyPaint`, `Meadow` і вбудовані шейдери Unity, зокрема `Sprites/Default`. Новий шейдер потребує справжньої збірки в Unity (Empires → Build Windows).

## Ресурси

- `Tools/patch_resources.py <тека гри> <назва> ...` вставляє ресурси в готову гру:
  - `Назва.bytes` стає TextAsset, а `.png` без `.bytes` — текстурою (DXT1 з mip-рівнями);
  - наявний ресурс замінюється, новий додається в `ResourceManager`, щоб його знаходив `Resources.Load`.
- `Tools/icons.py` малює фото для кнопок у `Assets/FoE/Resources/Icons.bytes`. Порядок фото вказано в скрипті. Нове фото додавайте в кінець і збільшуйте `Hud.Photos`.
- Для нових файлів у `Assets/FoE/Resources` потрібні `.meta` з новим guid. Найпростіше скопіювати `.meta` схожого файлу й замінити рядок `guid:`.

## Моделі

- Формат текстурованої моделі (`VillageScene.LoadTextured`):
  - int32 кількість вершин і кількість індексів;
  - для кожної вершини float32 позиція (3), нормаль (3) і UV (2);
  - int32 індекси.
  - Вісь Y угору. Текстура лежить поруч як `НазваSkin.png` і малюється шейдером `Uniform`.
- Прості будівлі й предмети роблять процедурно в Blender і запікають PBR в одну текстуру. Приклади:
  - `SourceArt/foundry.py` і `foundry_bake.py` — ливарня;
  - `SourceArt/windmill_bake.py` — млин на своїй ділянці;
  - `SourceArt/field.py` — плитки поля навколо млина (колосся й стерня, одна клітинка кожна);
  - складні моделі генерують у Meshy.
- Ригнуті моделі з Meshy перетворює скрипт у формат зі скелетом і кліпами (`SpearRig`, `SwordRig`). Наприклад, `python3 SourceArt/swordsman.py шлях/до/мечника.glb` записує `Swordsman.bytes` і `SwordsmanSkin.png`. Скрипт знаходить меч і повністю прив'язує його до правої кисті, щоб він не гнувся разом із ногою. Вихідний GLB (48 МіБ) у репозиторій не кладуть.
- Фрегат із набору кораблів запікає `python3 SourceArt/frigate.py шлях/до/frigate_static.glb`: 19 PBR-матеріалів Cycles зводить в одну текстуру `FrigateSkin.png`, модель спрощує до 37 тис. трикутників і записує в `Frigate.bytes` (ніс уздовж +X, ватерлінія на y = 0, 38 м корпусу — 6,5 клітинки). Вихідний набір (GLB 14 МіБ) у репозиторій не кладуть.
- Масштаб: людина заввишки 1,75, житло — близько 4,1. Шейдер `Uniform` не відсікає задні грані (`Cull Off`), тож двосторонні площини не треба дублювати.
