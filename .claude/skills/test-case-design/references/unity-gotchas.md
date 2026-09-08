# Unity固有の落とし穴とテストの書き方

Unityの実行モデルは通常の.NETと違うため、素直に書いたテストが「通るが何も保証していない」状態になりやすい。対象がUnityのAPIに触れる場合、以下を観点として必ず検討する。

## EditMode と PlayMode の使い分け

| | EditMode | PlayMode |
|---|---|---|
| 速度 | 速い(数ms) | 遅い(再生開始のコストがかかる) |
| フレーム進行 | しない | する |
| `Awake`/`Start`/`Update` | 自動では呼ばれない | 呼ばれる |
| 物理・アニメーション | 動かない | 動く |
| コルーチン | 実質使えない | 使える |

**原則: EditModeで書けるものはEditModeで書く。** 遅いテストは実行されなくなる。

そのために、ロジックを `MonoBehaviour` から純粋なC#クラスへ切り出す。テストを書きにくいと感じたら、それは設計の問題であることが多い。テストを無理に通す前に、切り出しを提案する。

PlayModeが必要なのは、フレーム進行・物理・コルーチン・シーン遷移・実際のライフサイクル順序を検証するときだけ。

```csharp
// PlayModeでフレームを進める
[UnityTest]
public IEnumerator Charge_3フレームで満タンになる()
{
    var go = new GameObject();
    var sut = go.AddComponent<Charger>();

    yield return null; // 1フレーム進む (Start が走る)
    yield return null;
    yield return null;

    Assert.That(sut.IsFull, Is.True);
    Object.Destroy(go);
}
```

`yield return new WaitForSeconds(1f)` は実時間を消費するので避ける。フレーム数で待つか、時間を注入可能にする。物理を待つときは `yield return new WaitForFixedUpdate()`。

## 破棄済みオブジェクトの「疑似null」

Unityで最も踏まれるバグ。`UnityEngine.Object` は `==` 演算子をオーバーロードしており、**破棄済みのオブジェクトは `== null` が true になる**。しかし C# の言語機能である `?.` `??` `is null` はこのオーバーロードを通らないため **false のまま**。

```csharp
Destroy(go);
go == null        // true  (Unityのオーバーロード)
go is null        // false (実オブジェクトは生きている)
go?.transform     // ぬるぽにならず、破棄済みオブジェクトにアクセスして例外
```

**観点として必ず入れる**: 破棄後に呼ばれたときの挙動。

```csharp
[Test]
public void Apply_破棄済みターゲットに対して例外を投げない()
{
    var target = new GameObject().AddComponent<Health>();
    Object.DestroyImmediate(target.gameObject); // EditModeでは Immediate

    Assert.That(() => sut.Apply(target, 10), Throws.Nothing);
}
```

EditModeでは `Destroy` は効かない(次フレームまで遅延され、そのフレームが来ない)。**EditModeテストでは `DestroyImmediate` を使う**。

## 静的状態の持ち越し

Project Settings の Enter Play Mode Options でドメインリロードを無効にしている場合(高速化のため一般的)、**static フィールドは再生のたびにリセットされない**。シングルトン、キャッシュ、イベントの購読リストが前のテストから持ち越される。

- `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` で明示的にリセットする実装になっているか、を観点にする
- テスト側では `[SetUp]` / `[TearDown]` で静的状態を初期化する
- **テストを単体で実行したときと全件実行したときで結果が変わらないか**を確認する。順序依存はここで出る

## GameObjectの後始末

生成したGameObjectを片付けないと、次のテストのシーンに残って干渉する。

```csharp
List<GameObject> _spawned = new();

GameObject Spawn() { var go = new GameObject(); _spawned.Add(go); return go; }

[TearDown]
public void TearDown()
{
    foreach (var go in _spawned) if (go != null) Object.DestroyImmediate(go);
    _spawned.Clear();
}
```

`FindObjectOfType` に依存するコードは、他テストの残骸を拾って不安定になる。

## ScriptableObjectの共有状態

エディタ上では `ScriptableObject` のアセットは**実体が1つ**で、テスト中に書き換えるとアセットファイルが変更される(そしてGitに差分が出る)。

- テストでは `ScriptableObject.CreateInstance<T>()` でインスタンスを作る
- アセットを直接参照する必要がある場合は、テスト後に値を戻すか、`Instantiate` して複製を使う
- 「ScriptableObjectをランタイムで書き換える設計」自体が、ビルド後とエディタで挙動が変わる(エディタは永続、ビルドは揮発)。観点として明示する

## MonoBehaviourのライフサイクル

- `Awake` は `AddComponent` した瞬間に呼ばれる。`Start` は次のフレーム(PlayModeのみ)
- 非アクティブな `GameObject` に `AddComponent` しても `Awake` は呼ばれない
- **複数オブジェクト間の `Awake` / `Start` の実行順序は保証されない**。順序に依存する初期化はバグ。テストで順序を入れ替えて検証する
- `OnEnable` / `OnDisable` はアクティブ切り替えのたびに呼ばれる。二重登録・解除漏れの観点を入れる
- コルーチンは `GameObject` が非アクティブになると停止し、再アクティブでも再開しない

## 浮動小数点とVector3

- `Vector3` の `==` は約 `1e-5` の誤差を許容する近似比較。`Assert.AreEqual` は完全一致なので**失敗する**
- NUnitでは `Vector3EqualityComparer.Instance` を使う

```csharp
Assert.That(actual, Is.EqualTo(expected).Using(Vector3EqualityComparer.Instance));
Assert.That(angle, Is.EqualTo(90f).Within(0.01f));
```

- `Quaternion` は `q` と `-q` が同じ回転を表す。数値比較ではなく `Quaternion.Angle(a, b) < tolerance` で見る
- ゼロベクトルの `normalized` はゼロベクトル(例外ではない)。正規化前提のコードは観点に入れる
- `Mathf.Approximately` は絶対値が大きいと極端に緩くなるので、許容誤差は明示するほうがよい

## 時間・フレームレート依存

`Time.deltaTime` を直接参照するコードは、テストでフレームレートを制御できない。

**注入する形に変える提案を先に行う**:

```csharp
public void Tick(float deltaTime) { ... }   // Update() から Time.deltaTime を渡す
```

こうするとEditModeで次の観点を全部書ける。

- `deltaTime = 0`(ポーズ、`timeScale = 0`)
- 極端に大きい `deltaTime`(フレームスパイク、アプリ復帰直後)。1フレームでクールダウンを飛び越えないか
- 累積誤差(0.016fを1000回足す)

`Time.timeScale = 0` にしたテストは、`[TearDown]` で必ず 1 に戻す。

## 乱数

`UnityEngine.Random` はグローバルな静的状態。テストでは `Random.InitState(seed)` で固定するか、`IRandom` として注入する。注入できればEditModeで「最小値が出たとき」「最大値が出たとき」を直接テストできる。

## 物理

`Rigidbody` は `FixedUpdate` でしか動かない。PlayModeで `yield return new WaitForFixedUpdate()` を必要回数繰り返す。`Physics.autoSimulation` を切って `Physics.Simulate(dt)` で明示的に進めると、決定的で速いテストになる。

## アセンブリ定義(.asmdef)

- テストアセンブリには Test Assemblies 用の `.asmdef` が必要(`nunit.framework.dll` と `UnityEngine.TestRunner` を参照)
- テスト対象の `internal` メンバにアクセスするには、対象アセンブリの `AssemblyInfo.cs` に `[assembly: InternalsVisibleTo("MyProject.Tests")]`
- ただし **`internal` を開けるより、public なAPIの振る舞いでテストできないかを先に検討する**。実装詳細に結びついたテストはリファクタのたびに壊れる

## モック

Unityでは `NSubstitute` が使いやすい(`Moq` も可)。ただし `MonoBehaviour` はモックできない(`new` できない)。モックしたくなったら、そのクラスはインターフェース越しの純粋なC#クラスに切り出すべきというサイン。

## 観点として毎回確認するUnity項目

対象がUnityに触れるとき、最低限この5つは検討する。

1. 破棄済みオブジェクトを渡されたら?
2. 静的状態・シングルトンは前のテストから持ち越されていないか?
3. floatの比較に許容誤差はあるか?
4. `deltaTime` が 0 または極端に大きいときは?
5. 生成したGameObjectを `TearDown` で片付けているか?
