# 共有グラフの回帰検査

.NET 10 SDKと、Nodeプロジェクトが通常参照するYMM4開発環境を使用する。次のコマンドを実行する。

```powershell
dotnet run --project tests\SharedGraphRegression\SharedGraphRegression.csproj --configuration Release
```

## 参照構成

このプロジェクトは本番の `Node/Node.csproj` を `ProjectReference` で参照する。製品ソースをテスト側へ個別に `Compile Link` する方式は使用しない。これにより、`Node.Editor.Command`、`GraphViewModel`、`NodeGraph`、`GraphSnapshot` などの型は、Node本体と同一のビルド成果物・依存関係から解決される。

Nodeプロジェクトには `InternalsVisibleTo("SharedGraphRegression")` を設定し、テストアセンブリから本番の `internal` APIへアクセスできるようにする。これはテスト対象のアセンブリ境界を維持したまま内部実装を検査するための設定であり、`private` メンバーを外部公開するものではない。

Nodeの通常ビルドではYMM4参照をCopy Localしない。一方、回帰検査からNodeをプロジェクト参照してビルドする場合に限り、Nodeプロジェクトが宣言するYMM4参照をテスト出力へコピーする。回帰検査のためだけにNodeプラグインをYMM4のpluginフォルダーへ配置するPostBuild処理は実行しない。

## テスト境界

WPFのエントリーポイントはSTAで起動し、本番の `NodeEditorViewModel`、`NodeEditorTabCollection`、`TabViewModel`、`GraphViewModel` を利用する。グラフライブラリの通知先だけは、YMM4の映像エフェクト実行環境から分離するための内部インターフェース `IGraphLibrarySubscriber` を実装したテストダブルに置き換える。本番の `NodeEffect` は弱参照を保持する内部アダプターを所有し、そのアダプターが同じインターフェースを実装する。WPF描画やDirect2Dによる画面描画自体は検査対象としない。

検査対象は、切替時の保留更新破棄、別IDからの遅延更新拒否、最新更新の採用、非同期保存の世代検査、保留更新中の旧状態の保存拒否、タブ再利用時の改名購読切替、背景更新時の選択維持、閉じたタブの再表示抑止、選択中タブの閉鎖時に隣接タブを選択する処理、タブ破棄時の購読解除、削除後の同一エントリー復元、共有先と配信元の分離、同名グラフの識別、並替のJSON保存復元、複製後のスナップショット置換の独立性である。加えて、Roslynで本番C#ソースの構文を検査する。

この検査は本番Nodeアセンブリを参照してコンパイルするが、ソリューション全体のビルドやYMM4実機検証を置き換えるものではない。

## Windows / YMM4での確認事項

| 操作 | 期待結果 |
| --- | --- |
| Aを開いてBへ切替後、AとBをそれぞれ改名する | タブとコンボボックスはBに追従し、Aの改名に反応しない |
| 同じ共有グラフの2タブの一方でノードを追加・削除する | 再生停止中でも他方の表示へ反映され、選択中タブが変わらない |
| 共有先に保留更新がある状態で別グラフへ切り替える | 切替前の更新が切替後へ混入しない |
| 共有更新直後に共有先を編集する | 古いライブグラフが共有元へ書き戻されない |
| グラフを切替後、Undo / Redoする | GraphIdとコンボボックス選択が一致する |
| 参照中のグラフを削除し、参照元で編集して復元後に改名する | 実行中の名称・ID・タブの改名購読が保持される |
| タブを閉じた後で共有更新を受信する | 閉じたタブが自動で開かない |
| エディターを何度も開閉し、エフェクトの選択を変える | 通知・ショートカットが重複せず、解除後のコントロールに通知しない |
| グラフを複製し、別々に編集してプロジェクトを保存・再読込する | ID、名前、配線、各エフェクトの引数が保持される |

プロジェクト切替時にYMM4がツールViewModelを再生成するかどうか、ライブラリのプロジェクト境界、削除情報のプロセスをまたいだ保持、64スロットのYMM4保存復元・再割当は、この回帰検査だけでは確認しない。


## Shared graph history and tab identity

Coordinator snapshots received after a subscription is established are treated as remote graph edits and assigned through the same YMM effect-property change path as local edits. The subsequent live-graph reconciliation remains marked as an external application, so it does not echo the update back into the Coordinator. Initial reconciliation during subscription setup remains state hydration and does not create a user-edit history entry.

Editor tabs are deduplicated by the pair of project-scoped library identity and shared GraphId. A second effect instance referencing the same shared graph selects the existing tab rather than creating another one. Graphs with the same GUID in different project libraries remain separate. Tab title subscriptions follow the current library entry and are detached when the tab is disposed.

The graph canvas expresses scale and pan in one RenderTransform group. Pointer-to-graph conversion remains the inverse mapping in GraphViewModel; node positions are stored and rendered in graph coordinates and are not independently scaled by NodeViewModel.
