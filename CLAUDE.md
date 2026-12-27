# CLAUDE.md

このファイルは、本リポジトリのコードを扱う際に Claude Code (claude.ai/code) へ提供するガイダンスです。

## プロジェクト概要

FRONTIER は Unity 3D で作られたグリッドベースの戦闘システムを持つタクティカル RPG です。C# で記述されており、Unity 2022 LTS を使用しています。

## コーディング規約

### ファイルフォーマット

- **文字コード**: UTF-8 BOM あり
- **改行コード**: CRLF

スクリプトファイルを新規作成・編集する際は必ずこの形式を維持すること。PowerShell で変換する場合は以下を使用する:

```powershell
$utf8Bom = New-Object System.Text.UTF8Encoding $true
$content = [System.IO.File]::ReadAllText($file)
$converted = $content -replace "(?<!\r)\n", "`r`n"
[System.IO.File]::WriteAllText($file, $converted, $utf8Bom)
```

### 既存処理の流用と共通化

機能の追加・修正では、そのクラス独自の処理を書く前に、必ず次の手順を踏むこと。

1. **探す**: 関数・フィールド・クラスを新設する前に、同じ目的の処理や状態が既に無いか検索する。名前だけでなく、参照している値や呼び出しているメソッド(例: `CurHP`、`AnimeConditionsTag.DIE`)でも検索する。似た機能(例: スキル攻撃に対する通常攻撃)の実装は、処理の流れを必ず最後まで読む。
2. **流用する**: 既にあればそれを使う。private などで呼べない場合は、複製せず、公開・移設を検討する。
3. **共通化する**: 同じ処理が2箇所以上で必要になる場合は、その値や状態を管理しているクラスへ置く。適切なクラスが無ければ共通クラスを作る。既存の処理を分岐で迂回する形(フラグやハンドラの追加など)は避ける。
4. **例外**: 流用・共通化によって、無関係な処理同士が依存する、責務が曖昧になる等の場合は、無理に行わず理由を報告する。影響範囲が依頼を大きく超える場合は、実装前に相談する。
5. **報告する**: 完了時に「流用した既存処理」「共通化したもの」「新設したものと、既存で代替できなかった理由」を記載する。

### マテリアルの配置ルール

`Assets/Resources/Materials` と `Assets/Game/Materials` の2箇所が存在するのは意図的です。

- `Assets/Resources/Materials` — `Resources.Load<Material>(path)` でパス文字列から動的ロードされる素材（例: `TileMaterialLibrary`, `ParryRingEffect`）
- `Assets/Game/Materials` — `PrefabRegistry` 等の `[SerializeField]` を通じて Inspector 上で直接参照される素材。`Resources.Load` からは参照されない

新規マテリアルを追加する際は、実行時に文字列パスでロードする必要があるかどうかで配置先を決めること。

## ビルド・テスト

Unity プロジェクトのため、CLI によるビルドコマンドはありません。Unity Editor (2022 LTS) でプロジェクトを開いてください。テストは Unity 組み込みの Test Runner (Window > General > Test Runner) から実行します。

このセッションでは uLoopMCP ツールを使って Unity Editor と直接やり取りできます（コンパイル、テスト実行、スクリーンショット、動的 C# コード実行など）。

CLI セッションからコンパイルしてエラーを確認する場合:
- `mcp__uLoopMCP__compile` — 開いている Editor でコンパイルをトリガーする
- `mcp__uLoopMCP__get-logs` — Console の出力を読み取る
- `mcp__uLoopMCP__run-tests` — Unity テストを実行する

## アーキテクチャ

### 依存性注入 (DI)

プロジェクトは **Zenject** を DI に使用しています。ルートインストーラは `Assets/Game/Scripts/System/DIInstaller.cs` で、全シングルトンサービス (`InputFacade`、`StageController`、`SequenceFacade`、`UserDomain` 等) をコンテナにバインドします。

**`HierarchyBuilderBase`** (`Assets/Game/Scripts/Utility/HierarchyBuilderBase.cs`) は、DI 注入が必要なすべてのオブジェクトを生成し、Unity ヒエラルキー上に配置し、必要に応じてコンテナへバインドする中央ファクトリです。非trivialな型の `new` 生成はすべてこのクラスの `InstantiateWithDiContainer<T>()` や `CreateComponentAndOrganizeWithDiContainer<T>()` を経由します。

**`LazyInject`** は初回アクセス時にフィールドを初期化する小さなヘルパーです:
```csharp
LazyInject.GetOrCreate(ref _myField, () => _hierarchyBld.InstantiateWithDiContainer<MyClass>(false));
```

### ゲームフロー

```
GameMain (MonoBehaviour エントリポイント)
  └─ GameRoutineController (FocusRoutineBase)
       └─ BattleRoutineController     (戦闘フェーズ。SubRoutineController)
            ├─ DeploymentPhaseHandler  (配置フェーズ)
            ├─ PlayerPhaseHandler      (プレイヤーフェーズ)
            ├─ EnemyPhaseHandler       (エネミーフェーズ)
            └─ OtherPhaseHandler       (その他フェーズ)

RecruitMain (RecruitScene のエントリポイント)
  └─ RecruitRoutineController (FocusRoutineBase)
       └─ RecruitPhaseHandler         (雇用・解雇フェーズ)
```

`GameRoutineController` は `BattleRoutineController`（戦闘本体）を駆動します。雇用・解雇は別シーン（RecruitScene）で、`RecruitRoutineController` が `RecruitPhaseHandler` を直接駆動します。各フェーズハンドラは `PhaseStateBase` サブクラスのステートマシンを駆動します。

### ステートマシン

ステートは `PhaseStateBase → StateBase → IState` を継承します。入力はクラス名の安定ハッシュをキーとして `RegisterInputCodes()` でステートごとに登録されます。基底クラスは毎フレームの `LateUpdate` で `TryShowTutorial()` を呼び出します。

### キャラクターシステム

- **呼称の使い分け**: 味方陣営のキャラクターは **Ally**、ゲームを操作する人とその手番・操作は **Player** と呼びます(例: `CHARACTER_TAG.ALLY`、`PlayerPhaseHandler`、`PlayerMoveOperation`、`PlayerCommandUI`)。使用者から見た自軍(敵が使えば敵側)は Ally ではなく **OwnSide** と呼びます(例: `TargetFaction.OWN_SIDE`、`IsOwnSideTargetSkill()`)。
- **`Character`**（基底 MonoBehaviour）— `Status`（シリアライズ済みステータス）、`BattleParameters`（戦闘一時データ）、`CameraParameter`、`TransformHandler`、`AnimationController`、`BattleLogicBase` を保持します。
- 具体型: `Ally`、`Enemy`、`Npc`、`Other`。
- **`BattleLogicBase`**（実行時にコンポーネントとして追加）— 戦闘中のロジックをすべて担います。サブクラス: `AllyBattleLogic`、`EnemyBattleLogic`、`OtherBattleLogic`。`ActionRangeController`、`SkillNotifierBase[]`、対戦相手参照を保持します。
- `BattleLogicBase` はシーンロード後に追加されるため `[SerializeField]` が使えません。そのため戦闘一時パラメータ (`BattleParameters`) は `Character` 自身にシリアライズされています。

### ステージ・グリッド

- **`StageController`** — グリッド操作全般のファサード。`GridCursorController`、`TileDataHandler`、`StageFileLoader`、`StageDirectionConverter` をラップします。経路探索は `Dijkstra` (`Assets/Game/Scripts/Utility/Dijkstra.cs`) を使用します。
- **`GridCursorController`** — 現在選択中のタイルと攻撃ターゲットを管理します。移動時は `Character` にバインドされます。内部的に UniRx を使用しています。
- タイルは 1×1 単位 (`TILE_SIZE = 1.0f`) で、グリッドは最大 25×25 です。
- 移動範囲・行動範囲は **`ActionRangeController`** が管理し、描画を `ActionableRangeRenderer`、経路追跡を `MovePathHandler` に委譲します。

### スキル

- スキルはアクティブスキル(戦闘中に能動的に使用)とパッシブスキル(装備しているだけで常時効果)に分かれ、ID・データ・所持数・装備枠をすべて別々に持ちます。
- アクティブスキルの定義は静的クラス **`ActiveSkillsData`** (`Assets/Game/Scripts/Combat/Skills/ActiveSkillsData.cs`、データは `Resources/SkillData/ActiveSkillData.json`) にあり、`ActiveSkillID` enum でインデックスされた `ActiveSkillsData.data[]` に格納されています。装備枠は `Status.EquipSkills` (`EQUIPABLE_ACTIVE_SKILL_MAX_NUM` 枠)。
- 各アクティブスキルは `SituationType`、`ActionType`、`RangeShape`、`TargetingMode`、コスト・パラメータフィールドを持ちます。
- `SituationType` は「いつ選べるか」(使用者から見て `OWN_PHASE` / `OTHER_PHASE`)、`ActionType` は「何をするか」を表します。
- **布石**(`ActionType.GROUNDWORK`)は自フェーズで使用し、相手のフェーズで効果を発揮するスキルです。使用中の布石は `GroundworkRegistry` が保持・判定し、`GroundworkDisplay` が表示します (`Assets/Game/Scripts/Combat/Groundwork/`)。
- パッシブスキルの定義は静的クラス **`PassiveSkillsData`** (`Resources/SkillData/PassiveSkillData.json`) にあり、`PassiveSkillID` enum でインデックスされます。装備枠は `Status.PassiveSkills` (`EQUIPABLE_PASSIVE_SKILL_MAX_NUM` 枠)。
- キャラクターの種別(`Status.characterTag` + `Status.PrefabIndex`)ごとに1つの**固有スキル**を持ちます。性質は常時効果ですがパッシブスキルとは独立した別物で、ID は **`UniqueSkillID`**、定義と種別との対応表は **`UniqueSkillsData`** (`Resources/SkillData/UniqueSkillData.json`) にあります。効果の表現(`PassiveEffect`: 効果の種類+強化段階ごとの効果量)のみをパッシブスキルと共有します。強化段階はレベルから決まり(`GradeUpLevels`、全種別共通)、固有スキル・段階とも Status には保存せず毎回求めます。型が別のため、所持・装備枠・売買の対象には構造上なりません。
- スキルIDは「系統」を表し、強化版(例: 攻撃力アップ+)は別IDにせず強化段階で表現します(同一系統の複数装備禁止をIDの比較で判定するため)。パッシブスキルのデータは強化段階ごとの配列 `Grades` を持ちます。
- 各スキル(アクティブ・パッシブ)は、装備出来る種別(1種別=1ジョブ)を `EquipableAllies` / `EquipableEnemies` に種別名(`ALLIES` / `ENEMIES` enum、`"ALL"` で全種別、空でその陣営は装備不可)で持ちます。判定は **`SkillEquipCondition`**(陣営ごとのビット列)が担い、`ActiveSkillsData.IsEquipable()` / `PassiveSkillsData.IsEquipable()` から呼びます。種別のenumは `PrefabRegistry` のプレハブの並び順と一致させます。
- `SkillNotifierBase` がスキルごとの通知を担い、ファクトリは `ActiveSkillsData.BuildSkillNotifierFactory()` で一度だけ構築されます。
- スキルアクションは `SkillActionBase` を継承します。

### シーケンス

**`SequenceFacade`** は `ISequence` オブジェクト（攻撃、自己バフ）を `SequenceHandler` にキューイングします。通常攻撃は `NormalAttackSequenceBase` の派生 (`CloseUpAttackSequence` / `InPlaceAttackSequence`)、スキル攻撃は `SkillActionSequence` (連携は `CooperativeSkillSequence`)、自己バフは `SelfBuffSequence` が担います。通常攻撃とスキル攻撃は構造が異なるため基底を共有せず、共通処理 (`CombatSequenceCleanup`、`DeathAnimationWaiter`) はコンポジションで共有します。シーケンスハンドラは `FocusRoutineBase` と同一オブジェクトであり、`SequenceFacade.Setup()` に渡されます。

### 入力システム

`InputFacade` が `InputContext` を管理します。ステートは安定ハッシュ (`Hash.GetStableHash(GetType().Name)`) をキーとして入力ハンドラを登録します。`PhaseStateBase` は各ボタン種別 (`Confirm`、`Cancel`、`Direction`、`Tool`、`Info`、`Sub1–4`、`Camera`) に対応する仮想 `CanAccept*` / `Accept*` メソッドを提供します。

### レジストリ

- **`PrefabRegistry`** — ヒエラルキーから注入される全プレハブ参照を保持します。
- **`FilePathRegistry`** — セーブ・ロード用のファイルパス定数を保持します。

### UI

`IUiSystem` / `UISystem` はあらゆる場所に注入される最上位の UI ファサードです。バトル UI、ステータスウィンドウ、チュートリアル UI はすべてここを経由してアクセスします。

### 主要定数

すべてのマジックナンバーは `Constants` 静的クラス (`Assets/Game/Scripts/Utility/Define.cs`) に集約されています。タイルサイズ、キャラクター上限数、ゲージ最大値、移動速度、タイミング定数などが含まれます。

## 名前空間

| 名前空間 | 主な担当 |
|---|---|
| `Frontier` | ルート・フロー (GameRoutineController, DiInstaller) |
| `Frontier.Entities` | キャラクター、AI、ActionRange、ステータス効果 |
| `Frontier.Battle` | BattleRoutineController、フェーズハンドラ |
| `Frontier.Combat` | スキル、パリィ、SkillsData |
| `Frontier.Stage` | タイル、GridCursorController、StageController |
| `Frontier.StateMachine` | PhaseStateBase、各ステートクラス |
| `Frontier.Sequences` | 攻撃・バフシーケンス |
| `Frontier.UI` | UISystem、プレゼンター |
| `Frontier.Input` | InputFacade、InputContext、InputCode |
| `Frontier.FormTroop` | 雇用・編成フェーズ |
| `Frontier.Tutorial` | TutorialFacade、TutorialPresenter |
| `Frontier.Registries` | PrefabRegistry、FilePathRegistry |
| `Frontier.Loaders` | BattleFileLoader、GeneralFileLoader |
