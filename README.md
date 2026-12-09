# Float Combat Numbers

[中文](#中文) | [English](#english)

> 让《杀戮尖塔 2》的伤害、格挡与生命值按**小数**真实结算并显示，而不是被截断成整数。

---

## English

A Slay the Spire 2 mod that settles and displays damage, block and HP as decimals instead of
truncating them to integers. Card and monster base values are unchanged — only the arithmetic
and the numbers you see become fractional.

Harnessed through Harmony: HP/block stay integers for the game (they are `ceil` mirrors), while
the mod keeps the authoritative decimal values. Supports configurable precision, and preserves
the fractional part of HP across save/load via a side-car file (the game save format is never
modified).

**Install:** download the zip from [Releases](https://github.com/miao-linn/FloatCombatNumbers/releases),
extract so the folder becomes `<game>/mods/FloatCombatNumbers/`, then launch the game.

**Build:** requires .NET SDK 9 and the game's own assemblies (see below).

---

## 中文

### 功能

- **小数结算**：伤害、格挡、血量按真实小数计算，4.3 点血的生物不会再被当成 5 点。
- **小数显示**：血条、格挡徽章、伤害飘字、敌人意图、卡面数值都可以显示小数。
- **精度可调**：0–4 位小数，可去掉末尾的 0。
- **存档保真**：存档只存整数 HP，Mod 用侧车文件 `hp-state.json` 记住小数部分，
  读档后恢复；**不改游戏存档格式**，关掉 Mod 后存档仍能正常读取。
- **与其他 Mod 共存**：启动时审计补丁挂载情况，若同一游戏方法被别的 Mod 也打了补丁会在日志里提示。

### 安装（玩家）

1. 到 [Releases](https://github.com/miao-linn/FloatCombatNumbers/releases) 下载最新的压缩包。
2. 解压到游戏目录的 `mods` 下，保证结构如下：

   ```
   <游戏目录>\mods\FloatCombatNumbers\
   ├─ FloatCombatNumbers.dll
   └─ FloatCombatNumbers.json
   ```

3. 启动游戏。首次运行会在同目录生成 `config.json`。

DLL 文件名必须等于 `FloatCombatNumbers.json` 里的 `id`，且两者放在同一目录。

### 配置

首次启动后，Mod 目录下会生成 `config.json`。修改后重启游戏生效。

| 键 | 默认值 | 说明 |
|---|---|---|
| `DecimalPlaces` | `2` | 保留的小数位数（0–4） |
| `ShortenTrailingZeros` | `true` | 去掉末尾的 0，例如 `89.5` 而不是 `89.50` |
| `ShowFractionalHp` | `true` | 血条与顶栏显示小数血量 |
| `ShowFractionalBlock` | `true` | 格挡徽章显示小数格挡 |
| `ShowFractionalNumbers` | `true` | 伤害飘字、敌人意图、卡面数值显示小数 |
| `VerboseLogging` | `false` | 日志中输出每个补丁目标的挂载细节 |
| `PersistFractionalHp` | `true` | 存读档时保留血量的小数部分 |

键名大小写不敏感。把 `DecimalPlaces` 设为 `0` 即等于关闭小数显示、只保留小数结算。

### 从源码编译

需要 **.NET SDK 9.0**；只需要游戏自带的三个程序集，不需要 Godot 编辑器。

```bat
dotnet build FloatCombatNumbers-src\FloatCombatNumbers.csproj -c Release -p:GameDir="D:\Steam\steamapps\common\Slay the Spire 2"
```

`GameDir` 指向含 `SlayTheSpire2.exe` 的那一层，工程会自动从
`<GameDir>\data_sts2_windows_x86_64\` 取 `sts2.dll`、`GodotSharp.dll`、`0Harmony.dll`。

等价写法（三选一）：

1. 设置环境变量 `STS2_GAME_DIR`，然后 `dotnet build -c Release`；
2. 把上面三个 DLL 拷到 `FloatCombatNumbers-src\libs\`，然后 `dotnet build -c Release`；
3. `-p:ModLibDir="某个目录\"`，目录里直接放三个 DLL。

> 这三个 DLL 属于游戏本体，**不随本仓库分发**。用你实际运行的游戏版本编译，
> 否则可能出现运行时 `TypeLoadException`。

产物位于 `FloatCombatNumbers-src\bin\Release\FloatCombatNumbers.dll`，把它和
`FloatCombatNumbers.json` 一起放进 `<游戏目录>\mods\FloatCombatNumbers\` 即可。

### 确认生效

启动游戏后在日志中搜索 `[FloatCombatNumbers]`：

- 正常：`ready (2 decimal places)` 与 `audit: N patch classes applied, M game methods patched.`
- 补丁点对不上（游戏更新改了方法）：`skipped ...` / `failed to patch ...`
- 逐类查看：把 `config.json` 的 `VerboseLogging` 设为 `true`

### 兼容性

- 游戏更新可能改动被补丁的方法；升级游戏后若日志出现 `skipped`，说明需要适配新版本。
- `affects_gameplay` 为 `true`：小数结算会改变战斗数值（例如溢出伤害、治疗上限），
  与追求原版整数结算的 Mod 混用前请自行评估。
- 存档兼容：Mod 不改存档结构，卸载后旧存档可直接读取（血量小数部分会丢失）。

### 项目结构

```
FloatCombatNumbers-src\
├─ FloatCombatNumbers.csproj   # 编译配置与游戏程序集引用解析
├─ FloatCombatNumbers.json     # Mod 清单（id / 名称 / 作者等）
├─ ModEntry.cs                 # 入口：读配置 → 打补丁 → 审计
├─ Core\                       # 小数状态、精确伤害记录、存档侧车、格式化
├─ Patches\                    # HP / 格挡 / 伤害 / 预览 / 存读档 / 显示的 Harmony 补丁
├─ Diagnostics\                # 启动审计
└─ README.md                   # 源码级详解（中文）
```

更深入的设计说明（每个补丁点为什么这么打）见
[源码 README](FloatCombatNumbers-src/README.md)。

### 许可证

[MIT](LICENSE) © miao-linn

《Slay the Spire 2》及相关素材版权归 Mega Crit 所有。本项目仅包含代码，不包含任何游戏资源。
