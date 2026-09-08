# テスト技法とNUnitでの書き方

観点(何をテストするか)を決めたあと、ケース(どの値でテストするか)を絞り込むための技法。

## 同値分割

入力を「同じ扱いになるはずのグループ」に分け、各グループから代表値を1つ選ぶ。有効同値(正常系)と無効同値(異常系)の両方を作る。

例: 年齢による料金区分 `0-5:無料 / 6-64:通常 / 65-:シニア`
- 有効同値: 3、30、70
- 無効同値: -1、極端に大きい値

同値分割だけでは境界のバグが落ちるので、必ず次の境界値分析とセットで使う。

## 境界値分析

同値クラスの端を狙う。オフバイワン(`<` と `<=` の取り違え)を直接潰せる、費用対効果の最も高い技法。

- 3値パターン: 境界の `-1, 境界, +1`
- 2値パターン(簡略): `境界, 境界+1`

`1 <= x <= 100` なら `0, 1, 2, 99, 100, 101`。時間の制約があるなら `0, 1, 100, 101` に落とす。

**floatの境界は「+1」が存在しない**ので、意味のある最小差分(`0.001f` など仕様上の精度)を使い、比較は許容誤差付きで行う。`float.Epsilon`(約1.4e-45)は0付近でしか意味を持たない。floatの有効桁数(ULP)は値の大きさに応じて指数的に広がるため、境界値がある程度大きいと`x + float.Epsilon == x`になり「境界+1のつもり」が境界と同一の値になる(例: `100f + float.Epsilon` は `100f` と等しい)。境界値が0(またはごく0に近い)場合を除き使わない。

```csharp
[TestCase(0, ExpectedResult = false)]
[TestCase(1, ExpectedResult = true)]
[TestCase(2, ExpectedResult = true)]
[TestCase(99, ExpectedResult = true)]
[TestCase(100, ExpectedResult = true)]
[TestCase(101, ExpectedResult = false)]
public bool IsValidLevel_境界値(int level) => LevelRule.IsValid(level);
```

## デシジョンテーブル

条件の組み合わせで結果が変わるロジック向け。条件を列挙し、真偽の全組み合わせを表にしてから、ありえない組み合わせを削る。

| # | 装備あり | クールダウン中 | MP足りる | 期待 |
|---|---|---|---|---|
| 1 | ○ | × | ○ | 発動 |
| 2 | ○ | × | × | MP不足エラー |
| 3 | ○ | ○ | ○ | クールダウンエラー |
| 4 | × | - | - | 装備なしエラー(他は評価されない) |

「他は評価されない」ケースを見つけたら、短絡評価の順序も仕様として固定されているか確認する。

`[TestCaseSource]` で表をそのままコードに落とすと、表と実装の対応が読み取りやすい。

```csharp
static readonly object[] SkillCases =
{
    new object[] { true,  false, true,  SkillResult.Success },
    new object[] { true,  false, false, SkillResult.NotEnoughMp },
    new object[] { true,  true,  true,  SkillResult.OnCooldown },
    new object[] { false, false, true,  SkillResult.NoWeapon },
};

[TestCaseSource(nameof(SkillCases))]
public void TryCast_条件の組み合わせ(bool equipped, bool cooling, bool hasMp, SkillResult expected)
```

## 状態遷移テスト

状態を持つもの(プレイヤーステート、ゲーム進行、UIフロー、接続状態)向け。

1. 状態遷移図を書く(状態 × イベント → 次状態 の表でよい)
2. **0スイッチ網羅**: すべての正しい遷移を1回ずつ通す
3. **1スイッチ網羅**: 連続する2遷移の組み合わせを通す。状態の持ち越しバグが出る
4. **不正遷移**: 表の空欄(許可されていない遷移)を叩き、無視されるか例外が出るかを検証する

不正遷移のテストは抜けやすいが、実務で最も効く。「Dead状態でJumpを呼んだら?」は必ず1ケース書く。

| 現在状態 \ イベント | Jump | Damage | Die |
|---|---|---|---|
| Idle | Jumping | Damaged | Dead |
| Jumping | **不正** | Damaged | Dead |
| Dead | **不正** | **不正** | **不正** |

## ペアワイズ(All-pairs)

パラメータが多く全組み合わせが現実的でないとき、「任意の2因子の組み合わせはすべて含む」ケース集合に圧縮する。3因子以上の相互作用は落ちるので、既知の危険な組み合わせは手で足す。

NUnitには組み込みの `[Pairwise]` がある。

```csharp
[Test, Pairwise]
public void 設定の組み合わせ(
    [Values("ja", "en", "zh")] string locale,
    [Values(true, false)] bool vibration,
    [Values(Quality.Low, Quality.Mid, Quality.High)] Quality quality)
```

全組み合わせを試したい場合は `[Combinatorial]`(既定)、対応する値同士を順に組む場合は `[Sequential]`。

## ホワイトボックス(カバレッジ)の目安

| 基準 | 内容 |
|---|---|
| C0 命令網羅 | 全ステートメントを1回以上通す |
| C1 分岐網羅 | 各分岐の true/false 両方を通す |
| MC/DC | 複合条件の各項が単独で結果を変えることを示す |

**C1を目標にし、複雑な条件式だけMC/DCを意識する**のが現実的。ただしカバレッジは「テストが通った行の割合」でしかなく、アサートしていない行もカウントされる。カバレッジの数字を目的にしない。

Unityでは Test Framework の Code Coverage パッケージで計測できる。

## Property-based testing

個別のケースではなく「入力が何であれ成り立つ性質」を書き、フレームワークに入力を生成させる。人間が思いつかない境界を探してくれる。

C#では **CsCheck** か **FsCheck**(NUnit連携あり)。次のような性質が書ける対象に効く。

- 往復変換: `Deserialize(Serialize(x)) == x`
- 不変条件: ソート後も要素数と多重集合が変わらない
- 冪等性: `Normalize(Normalize(x)) == Normalize(x)`
- 参照実装との一致: 最適化版と素朴な実装の結果が一致する

セーブデータのシリアライズ、座標変換、インベントリのスタック処理などは特に相性がよい。

## ミューテーションテスト

プロダクトコードを機械的に書き換え(`>` を `>=` に、`+` を `-` に等)、テストが落ちるかを見る。カバレッジは高いのに実質何も検証していないテストを炙り出せる。

.NETでは **Stryker.NET**。Unityプロジェクトでは、ロジックを純粋なC#アセンブリ(`.asmdef` で UnityEngine 非依存)に切り出しておくと適用しやすい。全体に常時かけるのではなく、重要なドメインロジックに絞って定期的に回す使い方が現実的。

## NUnit のアサーション

制約モデル(`Assert.That`)を使う。失敗メッセージが読みやすく、floatの許容誤差やコレクションの検証が書きやすい。

```csharp
Assert.That(actual, Is.EqualTo(expected));
Assert.That(hp, Is.EqualTo(0.0f).Within(1e-5f));         // float は必ず許容誤差
Assert.That(pos, Is.EqualTo(new Vector3(1,0,0)).Using(Vector3EqualityComparer.Instance));
Assert.That(list, Is.Empty);
Assert.That(list, Has.Count.EqualTo(3));
Assert.That(list, Is.EquivalentTo(expected));            // 順序を問わない
Assert.That(list, Is.Ordered.By(nameof(Item.Priority))); // 順序を問う
Assert.That(() => sut.Apply(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
Assert.That(sut.Name, Does.StartWith("Player"));

// 複数の観点をどうしても1テストで見るときは、全部評価させる
Assert.Multiple(() => { ... });
```

`Assert.Multiple` は「1テスト1観点」の例外ではなく、**同じ1つの振る舞いを複数の側面から見る**場合の手段(例: 生成された結果オブジェクトの各フィールド)。無関係な観点をまとめる用途には使わない。
