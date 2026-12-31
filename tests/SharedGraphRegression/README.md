# 共有グラフの回帰検査

.NET 10 SDKと、Nodeプロジェクトが通常参照するYMM4開発環境を使用する。次のコマンドを実行する。

```powershell
dotnet run --project tests\SharedGraphRegression\SharedGraphRegression.csproj --configuration Release
```

## 参照構成

このプロジェクトは本番の `Node/Node.csproj` を `ProjectReference` で参照する。製品ソースをテスト側へ個別に `Compile Link`
する方式は使用しない。これにより、`Node.Editor.Command`、`GraphViewModel`、`NodeGraph`、`GraphSnapshot`
などの型は、Node本体と同一のビルド成果物・依存関係から解決される。

Nodeプロジェクトには `InternalsVisibleTo("SharedGraphRegression")` を設定し、テストアセンブリから本番の `internal`
APIへアクセスできるようにする。これはテスト対象のアセンブリ境界を維持したまま内部実装を検査するための設定であり、`private`
メンバーを外部公開するものではない。

Nodeの通常ビルドではYMM4参照をCopy
Localしない。一方、回帰検査からNodeをプロジェクト参照してビルドする場合に限り、Nodeプロジェクトが宣言するYMM4参照をテスト出力へコピーする。回帰検査のためだけにNodeプラグインをYMM4のpluginフォルダーへ配置するPostBuild処理は実行しない。

## テスト境界

WPFのエントリーポイントはSTAで起動し、本番の `NodeEditorViewModel`、`NodeEditorTabCollection`、`TabViewModel`、
`GraphViewModel` を利用する。グラフライブラリの通知先だけは、YMM4の映像エフェクト実行環境から分離するための内部インターフェース
`IGraphLibrarySubscriber` を実装したテストダブルに置き換える。本番の `NodeEffect`
は弱参照を保持する内部アダプターを所有し、そのアダプターが同じインターフェースを実装する。WPF描画やDirect2Dによる画面描画自体は検査対象としない。

検査対象は、切替時の保留更新破棄、別IDからの遅延更新拒否、最新更新の採用、非同期保存の世代検査、保留更新中の旧状態の保存拒否、タブ再利用時の改名購読切替、背景更新時の選択維持、閉じたタブの再表示抑止、選択中タブの閉鎖時に隣接タブを選択する処理、タブ破棄時の購読解除、削除後の同一エントリー復元、共有先と配信元の分離、同名グラフの識別、並替のJSON保存復元、複製後のスナップショット置換の独立性である。加えて、Roslynで本番C#ソースの構文を検査する。

この検査は本番Nodeアセンブリを参照してコンパイルするが、ソリューション全体のビルドやYMM4実機検証を置き換えるものではない。

## Windows / YMM4での確認事項

| 操作                             | 期待結果                             |
|--------------------------------|----------------------------------|
| Aを開いてBへ切替後、AとBをそれぞれ改名する        | タブとコンボボックスはBに追従し、Aの改名に反応しない      |
| 同じ共有グラフの2タブの一方でノードを追加・削除する     | 再生停止中でも他方の表示へ反映され、選択中タブが変わらない    |
| 共有先に保留更新がある状態で別グラフへ切り替える       | 切替前の更新が切替後へ混入しない                 |
| 共有更新直後に共有先を編集する                | 古いライブグラフが共有元へ書き戻されない             |
| グラフを切替後、Undo / Redoする          | GraphIdとコンボボックス選択が一致する           |
| 参照中のグラフを削除し、参照元で編集して復元後に改名する   | 実行中の名称・ID・タブの改名購読が保持される          |
| タブを閉じた後で共有更新を受信する              | 閉じたタブが自動で開かない                    |
| エディターを何度も開閉し、エフェクトの選択を変える      | 通知・ショートカットが重複せず、解除後のコントロールに通知しない |
| グラフを複製し、別々に編集してプロジェクトを保存・再読込する | ID、名前、配線、各エフェクトの引数が保持される         |

プロジェクト切替時にYMM4がツールViewModelを再生成するかどうか、ライブラリのプロジェクト境界、削除情報のプロセスをまたいだ保持、64スロットのYMM4保存復元・再割当は、この回帰検査だけでは確認しない。

## Port edit history

A user-originated input-port change goes through `NodeGraph.SetInputValue`. If no edit transaction is already active,
that method opens and closes one itself; if a control already began an explicit transaction, the value write
participates in that transaction and does not create a nested commit. This also covers dynamic input-container
properties: a graph-owned `InputsContainer.PropertyChanged` now routes its flattened input key through `SetInputValue`,
rather than changing only the `InputPort` cache. The custom-editor shadow copy-back likewise writes through the owning
graph when it reaches the real `NodeLogic`.

Control defaults and dynamic-container value restoration use `SetInputValueWithoutCommit` or detached-node local writes.
Their `GraphChanged` notification is marked `IsNonUndoable`: editor subscribers can refresh the visible value, while the
Node snapshot broadcaster ignores it. The final `GraphChanged` notification raised by `EndEdit` is separately marked
with `IsFinishingEdit`; the fallback graph broadcaster ignores that notification and lets the `Committed` path own the
snapshot save.

The regression checks cover standalone input writes, writes inside explicit edit transactions, default hydration without
a commit, graph-owned dynamic-container property changes, standalone visual-state writes, and visual-state writes inside
an explicit transaction. They also ensure the final notification is distinguished from uncommitted graph changes.

## Direct2D fan-out boundary

An `OutputPort` can feed multiple `InputPort` instances. Before this change, all consumers received the same live
`ImageWrapper` output, allowing separate downstream Direct2D Effect graphs to reference one active upstream Effect
output directly. For an `ImageWrapper` output with more than one connected consumer, the port now records a single
command-list boundary using the evaluation DeviceContext and returns that command list to every consumer.
Single-consumer image outputs and non-image ports remain on the direct path. The boundary is released on output
invalidation, fan-out reduction, or device-context change.

The command list records a draw of the source image; it is not a bitmap copy. This makes the shared upstream input a
single recorded graph node rather than wiring the same live effect output independently into multiple downstream graphs.
The regression check verifies the fan-out threshold and its reduction after disconnecting a consumer, but only YMM4
runtime playback can confirm all effect combinations.

## Nested effects and Direct2D resources

A generated effect node inside the Node graph produces an intermediate image, not a timeline item. Its nested processor
still receives YMM4's `EffectDescription` because the processor API uses it for item timing and animation, but the
returned `DrawDescription` is not applied to that intermediate image. The enclosing `NodeEffect` returns the timeline
`DrawDescription` to YMM4, so item placement, scale, rotation, and opacity are applied at the outer timeline boundary
rather than once for every nested effect node.

No transform metadata is added to `ImageWrapper` or `GraphContext`. The intermediate image pipeline carries the image
only; it does not carry or apply a second item-level transform.

Each `NodeLogic` records the native pointer of the Direct2D device context used for its cached resources. If a later
evaluation uses a different device context, the node disposes its cached Direct2D resources and invalidates its output
before recalculating. `VideoEffectsLoader` also tracks the native context pointer of its nested `IVideoEffectProcessor`,
rather than relying only on the `IGraphicsDevicesAndContext` wrapper reference; it recreates the nested processor if
that wrapper remains the same while its native DeviceContext changes.

This protects against reuse of a graph's cached Direct2D objects across processor/device-context changes. It does not
substitute for YMM4 runtime verification of all possible causes of Direct2D graph-configuration failures.
