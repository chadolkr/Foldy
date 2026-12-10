# -*- coding: utf-8 -*-
"""코드(C#) 안 글. (키, ko, en, es, ja, zh-Hans). ko는 코드의 문자열과 똑같아야 cs_tool.py apply가 바꾼다."""

CS = [
    # 명령 이름 (모든 명령·Ctrl+Space·단축키 설정)
    ("cmd.copyOther", '반대쪽 창으로 복사', 'Copy to the other side', 'Copiar al otro lado', "反対側へコピー", "复制到另一窗格"),
    ("cmd.moveOther", '반대쪽 창으로 옮기기', 'Move to the other side', 'Mover al otro lado', "反対側へ移動", "移动到另一窗格"),
    ("cmd.newFolder", "새 폴더", "New folder", "Nueva carpeta", "新しいフォルダー", "新建文件夹"),
    ("cmd.rename", "이름 바꾸기", "Rename", "Cambiar nombre", "名前の変更", "重命名"),
    ("cmd.recycle", "휴지통으로 삭제", "Delete to Recycle Bin", "Eliminar a la papelera", "ごみ箱へ削除", "删除到回收站"),
    ("cmd.deletePermanent", '완전히 지우기', 'Delete for good', 'Borrar para siempre', "完全に削除", "永久删除"),
    ("cmd.fromTemplate", '폴더 틀로 새 폴더', 'New folder from a ready-made structure', 'Nueva carpeta con una estructura lista', "テンプレートから新規フォルダー", "用模板新建文件夹"),
    ("cmd.wizard", '폴더 만들기 도우미', 'Folder setup helper', 'Asistente para crear carpetas', "フォルダーウィザード", "文件夹向导"),
    ("cmd.organize", "이 폴더 정리하기", "Tidy this folder", "Ordenar esta carpeta", "このフォルダーを整理", "整理此文件夹"),
    ("cmd.editDescription", "폴더 설명 편집", "Edit folder description", "Editar la descripción de la carpeta", "フォルダーの説明を編集", "编辑文件夹说明"),
    ("cmd.switchPane", '반대쪽 창으로 가기', 'Go to the other side', 'Ir al otro lado', "もう一方の画面へ", "切换到另一窗格"),
    ("cmd.newTab", "새 탭", "New tab", "Nueva pestaña", "新しいタブ", "新建标签页"),
    ("cmd.closeTab", "탭 닫기", "Close tab", "Cerrar pestaña", "タブを閉じる", "关闭标签页"),
    ("cmd.nextTab", "다음 탭", "Next tab", "Pestaña siguiente", "次のタブ", "下一个标签页"),
    ("cmd.prevTab", "이전 탭", "Previous tab", "Pestaña anterior", "前のタブ", "上一个标签页"),
    ("cmd.search", "파일 이름 검색", "Search file names", "Buscar nombres de archivo", "ファイル名で検索", "搜索文件名"),
    ("cmd.path", '폴더 위치 적기', 'Type a folder location', 'Escribir la ubicación de una carpeta', "パスを入力", "输入路径"),
    ("cmd.refresh", "새로 고침", "Refresh", "Actualizar", "最新の情報に更新", "刷新"),
    ("cmd.back", "뒤로", "Back", "Atrás", "戻る", "后退"),
    ("cmd.forward", "앞으로", "Forward", "Adelante", "進む", "前进"),
    ("cmd.up", "위로", "Up", "Subir", "上へ", "向上"),
    ("cmd.terminal", "터미널 열기 (기본 셸)", "Open terminal (default shell)", "Abrir terminal (shell predeterminado)", "ターミナルを開く (既定のシェル)", "打开终端（默认 Shell）"),
    ("cmd.terminalAdmin", "관리자 터미널 열기", "Open admin terminal", "Abrir terminal de administrador", "管理者ターミナルを開く", "打开管理员终端"),
    ("cmd.cmd", "명령 프롬프트 열기", "Open Command Prompt", "Abrir Símbolo del sistema", "コマンド プロンプトを開く", "打开命令提示符"),
    ("cmd.cmdAdmin", "관리자 명령 프롬프트 열기", "Open admin Command Prompt", "Abrir Símbolo del sistema como administrador", "管理者コマンド プロンプトを開く", "打开管理员命令提示符"),
    ("cmd.hidden", "숨김 파일 보기 켜기/끄기", "Show/hide hidden files", "Mostrar/ocultar archivos ocultos", "隠しファイルの表示/非表示", "显示/隐藏隐藏文件"),
    ("cmd.analysis", "폴더 분석", "Folder analysis", "Análisis de carpetas", "フォルダー分析", "文件夹分析"),
    ("cmd.ai", "AI 연결 (MCP)", "AI connection (MCP)", "Conexión con IA (MCP)", "AI 接続 (MCP)", "AI 连接（MCP）"),
    ("cmd.preview", "미리보기 창 보이기/숨기기", "Show/hide preview pane", "Mostrar/ocultar vista previa", "プレビュー画面の表示/非表示", "显示/隐藏预览窗格"),
    ("cmd.tree", '왼쪽 폴더 목록 보이기/숨기기', "Show/hide folder tree", "Mostrar/ocultar el árbol de carpetas", "フォルダーツリーの表示/非表示", "显示/隐藏文件夹树"),
    ("cmd.sidebar", '왼쪽 메뉴 접기/펼치기', 'Collapse/expand the left menu', 'Contraer/expandir el menú izquierdo', '左のメニューの折りたたみ/展開', '折叠/展开左侧菜单'),
    ("cmd.pin", "지금 폴더를 자주 쓰는 폴더에 고정/해제", "Pin/unpin the current folder", "Fijar/desfijar la carpeta actual", "今のフォルダーの固定/解除", "固定/取消固定当前文件夹"),
    ("cmd.images", "이미지만 보기 켜기/끄기", "Images only on/off", "Solo imágenes: activar/desactivar", "画像だけ表示のオン/オフ", "开启/关闭仅显示图片"),
    ("cmd.git", "Git 뷰 열기", "Open Git view", "Abrir la vista de Git", "Git 画面を開く", "打开 Git 视图"),
    ("cmd.blame", "Git: 이 파일 Blame", "Git: blame this file", "Git: blame de este archivo", "Git: このファイルの Blame", "Git：Blame 此文件"),
    ("cmd.sftp", "SFTP 서버에 연결", "Connect to SFTP server", "Conectar a un servidor SFTP", "SFTP サーバーに接続", "连接 SFTP 服务器"),
    ("cmd.palette", "모든 명령 보기", "Show all commands", "Ver todos los comandos", "すべてのコマンドを表示", "显示所有命令"),
    ("cmd.quickSearch", "빠른 검색 (기능·파일, 다른 프로그램에서도)", "Quick search (features and files, from any program)", "Búsqueda rápida (funciones y archivos, desde cualquier programa)", "クイック検索 (機能・ファイル、ほかのアプリからも)", "快速搜索（功能和文件，在任何程序中）"),
    ("cmd.settings", "설정", "Settings", "Configuración", "設定", "设置"),
    ("cmd.help", "도움말", "Help", "Ayuda", "ヘルプ", "帮助"),
    ("cmd.update", "업데이트 확인", "Check for updates", "Buscar actualizaciones", "更新を確認", "检查更新"),

    # 설정 선택지
    ("set.none", "없음", "None", "Ninguno", "なし", "无"),
    ("set.keys.same", "같은 단축키: ", "Same shortcut: ", "Mismo atajo: ", "同じショートカット: ", "相同快捷键："),
    ("set.theme.system", 'Windows 설정 따르기', "Use system setting", "Usar la configuración del sistema", "システム設定に従う", "跟随系统设置"),
    ("set.theme.light", '밝게', "Light", "Claro", "ライト", "浅色"),
    ("set.theme.dark", '어둡게', 'Dark', "Oscuro", "ダーク", "深色"),
    ("set.theme.retro", "레트로", "Retro", "Retro", "レトロ", "复古"),
    ("set.accent.foldy", "Foldy 오렌지", "Foldy orange", "Naranja Foldy", "Foldy オレンジ", "Foldy 橙"),
    ("set.accent.windows", 'Windows 포인트 색', "Windows accent color", "Color de acento de Windows", "Windows のアクセントカラー", "Windows 强调色"),
    ("set.density.compact", '촘촘하게', "Compact (24 px rows)", "Compacto (filas de 24 px)", "詰める (行 24)", "紧凑（行高 24）"),
    ("set.density.normal", '보통', "Normal (28 px rows)", "Normal (filas de 28 px)", "標準 (行 28)", "标准（行高 28）"),
    ("set.density.relaxed", '널널하게', "Relaxed (32 px rows)", "Amplio (filas de 32 px)", "ゆったり (行 32)", "宽松（行高 32）"),
    ("set.md.foldy", "Foldy 뷰어로 보기 (기본)", "View in Foldy (default)", "Ver en Foldy (predeterminado)", "Foldy のビューアーで表示 (既定)", "用 Foldy 查看（默认）"),
    ("set.md.app", "등록된 앱으로 열기 (없으면 Foldy)", "Open with the registered app (or Foldy if none)", "Abrir con la app registrada (o Foldy si no hay)", "登録されたアプリで開く (なければ Foldy)", "用已关联的应用打开（没有则用 Foldy）"),
    ("set.term.auto", "자동 (Windows Terminal이 있으면 사용)", "Automatic (Windows Terminal if installed)", "Automático (Windows Terminal si está instalado)", "自動 (Windows Terminal があれば使う)", "自动（如有 Windows Terminal 则使用）"),
    ("set.term.console", "콘솔 창", "Console window", "Ventana de consola", "コンソール ウィンドウ", "控制台窗口"),
    ("set.shell.cmd", "명령 프롬프트 (cmd)", "Command Prompt (cmd)", "Símbolo del sistema (cmd)", "コマンド プロンプト (cmd)", "命令提示符（cmd）"),
    ("set.update.auto", "자동으로 설치", "Install automatically", "Instalar automáticamente", "自動でインストール", "自动安装"),
    ("set.update.notify", "내려받고 알림만", "Download and notify only", "Solo descargar y avisar", "ダウンロードして通知だけ", "仅下载并通知"),
    ("set.update.off", "사용 안 함", "Off", "Desactivado", "使わない", "关闭"),
    ("set.channel.stable", '안정된 판만 받기', "Stable", "Estable", "安定版", "稳定版"),
    ("set.channel.beta", '새 기능 먼저 받기 (베타)', "Beta", "Beta", "ベータ", "测试版"),

    # 확인 창
    ("dlg.ok", "확인", "OK", "Aceptar", "OK", "确定"),
    ("dlg.cancel", "그만두기", "Cancel", "Cancelar", "やめる", "取消"),

    # 파일 작업 (상태 줄·작업 줄)
    ("ops.adminCancelled", 'Windows가 허락을 물었을 때 [아니요]를 눌러서 멈췄어요', "Running as administrator was cancelled", "Se canceló la ejecución como administrador", "管理者としての実行がキャンセルされました", "已取消以管理员身份运行"),
    ("ops.selectFirst", '먼저 파일을 골라 주세요', "Select files first", "Selecciona archivos primero", "先にファイルを選んでください", "请先选择文件"),
    ("ops.noOtherFolder", '반대쪽 창에 열린 폴더가 없어요', 'No folder is open on the other side', 'No hay ninguna carpeta abierta en el otro lado', "反対側の画面にフォルダーのタブがありません", "另一窗格没有文件夹标签页"),
    ("ops.move", "이동", "move", "mover", "移動", "移动"),
    ("ops.copy", "복사", "copy", "copiar", "コピー", "复制"),
    ("ops.sftpDeleteWarn", "잠깐만요! 서버에는 휴지통이 없어요. 🙂\n지우면 되살릴 수 없으니 한 번만 더 확인해 주세요.\n\n", "Just a moment! Servers have no Recycle Bin. 🙂\nDeleted files can't be restored, so please check once more.\n\n", "¡Un momento! Los servidores no tienen papelera. 🙂\nLo que borres no se podrá recuperar, así que revísalo una vez más.\n\n", "ちょっと待って! サーバーにはごみ箱がありません。🙂\n消すと戻せないので、もう一度だけ確認してください。\n\n", "请稍等！服务器上没有回收站。🙂\n删除后无法恢复，请再确认一次。\n\n"),
    ("ops.deleteCancelled", '지우기를 그만뒀어요', "Delete cancelled", "Eliminación cancelada", "削除をやめました", "已取消删除"),
    ("ops.toRecycle", "휴지통으로", "to Recycle Bin", "a la papelera", "ごみ箱へ", "移到回收站"),
    ("ops.badName", '이름에는 \\ / : * ? " < > | 를 쓸 수 없어요', "The name contains characters that aren't allowed: \\ / : * ? \" < > |", "El nombre contiene caracteres no permitidos: \\ / : * ? \" < > |", "名前に使えない文字があります: \\ / : * ? \" < > |", "名称中包含不允许的字符：\\ / : * ? \" < > |"),
    ("ops.cancelled", '그만뒀어요', "Cancelled", "Cancelado", "キャンセルしました", "已取消"),
    ("ops.cantOpen", '열 수 없어요: {0}', "Can't open: {0}", "No se puede abrir: {0}", "開けません: {0}", "无法打开：{0}"),
    ("ops.cantOpenTerminal", '터미널을 열 수 없어요: {0}', "Can't open the terminal: {0}", "No se puede abrir la terminal: {0}", "ターミナルを開けません: {0}", "无法打开终端：{0}"),
    ("ops.job.recycle", "{0} 휴지통으로", "{0} to Recycle Bin", "{0} a la papelera", "{0} をごみ箱へ", "{0} 移到回收站"),
    ("ops.err.locked", '다른 프로그램이 쓰고 있거나 옮길 수 없게 막힌 파일이 있어서 다 옮기지 못했어요. 쓰고 있는 프로그램을 닫고 다시 해 보세요.', "Some files are in use by another program or need permission, so not everything was moved. Close the program using them and try again.", "Algunos archivos están en uso por otro programa o necesitan permiso, así que no se movió todo. Cierra el programa que los usa y vuelve a intentarlo.", "ほかのプログラムが使っているか権限がないファイルがあり、すべては移せませんでした。使っているプログラムを閉じてもう一度お試しください。", "有些文件正被其他程序使用或没有权限，未能全部移动。请关闭正在使用它们的程序后再试一次。"),
    # 같은 폴더에 Ctrl+끌어 놓기·붙여넣기 → 탐색기와 같은 "이름 - 복사본" (1.22.0, 1.22.1)
    ("ops.job.duplicate", "{0} 복사본 만들기", "Make a copy of {0}", "Hacer una copia de {0}", "{0} のコピーを作成", "创建 {0} 的副本"),
    ("ops.duplicateUnsupported", "여기서는 같은 폴더에 복사본을 만들 수 없어요.", "Can't make a copy in the same folder here.", "Aquí no se puede hacer una copia en la misma carpeta.", "ここでは同じフォルダーにコピーを作れません。", "此处无法在同一文件夹中创建副本。"),
    ("pane.dropHint.duplicate.title", "놓으면 복사본을 만들어요", "Drop to make a copy", "Suelta para hacer una copia", "ドロップするとコピーを作ります", "松开即可创建副本"),
    ("pane.dropHint.duplicate.tip", "같은 폴더라 탐색기처럼 '이름 - 복사본'으로 복사해요.", "Same folder, so it's copied as 'name - Copy', like File Explorer.", "Es la misma carpeta, así que se copia como 'nombre - copia', como en el Explorador.", "同じフォルダーなので、エクスプローラーと同じく「名前 - コピー」としてコピーします。", "同一文件夹，会像文件资源管理器一样复制为“名称 - 副本”。"),
    # Ctrl+Z 되돌리기 (1.25.0, 탐색기와 같음)
    ("cmd.undo", "되돌리기", "Undo", "Deshacer", "元に戻す", "撤销"),
    ("undo.rename", "'{0}' 이름 바꾸기", "renaming '{0}'", "cambiar el nombre de '{0}'", "「{0}」の名前の変更", "重命名“{0}”"),
    ("undo.newFolder", "'{0}' 만들기", "creating '{0}'", "crear '{0}'", "「{0}」の作成", "新建“{0}”"),
    ("undo.copy", "{0} 복사", "copying {0}", "copiar {0}", "{0} のコピー", "复制 {0}"),
    ("undo.move", "{0} 옮기기", "moving {0}", "mover {0}", "{0} の移動", "移动 {0}"),
    ("undo.recycle", "{0} 휴지통으로 보내기", "sending {0} to the Recycle Bin", "enviar {0} a la Papelera", "{0} をごみ箱へ移動", "将 {0} 移到回收站"),
    ("undo.job", "되돌리는 중: {0}", "Undoing {0}", "Deshaciendo: {0}", "元に戻しています: {0}", "正在撤销：{0}"),
    ("undo.done", "되돌렸어요: {0}", "Undone: {0}", "Deshecho: {0}", "元に戻しました: {0}", "已撤销：{0}"),
    ("undo.partial", "되돌렸어요: {0}. 그사이 바뀐 {1}개는 그대로 두었어요.", "Undone: {0}. {1} item(s) changed in the meantime were left as they are.", "Deshecho: {0}. {1} elemento(s) que cambiaron mientras tanto se dejaron como están.", "元に戻しました: {0}。その間に変わった {1} 個はそのままにしました。", "已撤销：{0}。其间有变化的 {1} 项保持原样。"),
    ("undo.gone", "되돌릴 것이 없어요. {0} 뒤에 이미 바뀌었어요.", "Nothing to undo. Things changed after {0}.", "No hay nada que deshacer. Las cosas cambiaron después de {0}.", "元に戻すものがありません。{0} のあとで変わっています。", "没有可撤销的内容。{0} 之后已有变化。"),
    ("undo.nothing", "되돌릴 작업이 없어요. Foldy에서 한 이름 바꾸기·복사·옮기기·휴지통으로 보내기를 되돌려요.", "Nothing to undo. Ctrl+Z undoes renaming, copying, moving and sending to the Recycle Bin done in Foldy.", "No hay nada que deshacer. Ctrl+Z deshace cambios de nombre, copias, movimientos y envíos a la Papelera hechos en Foldy.", "元に戻す操作がありません。Foldy で行った名前の変更・コピー・移動・ごみ箱への移動を元に戻せます。", "没有可撤销的操作。Ctrl+Z 可撤销在 Foldy 中进行的重命名、复制、移动和移到回收站。"),
    ("undo.busy", "하던 작업이 끝난 뒤에 되돌릴 수 있어요.", "You can undo once the current job is finished.", "Podrás deshacer cuando termine la tarea en curso.", "いまの作業が終わってから元に戻せます。", "当前任务完成后才能撤销。"),
    ("undo.failed", "되돌리지 못했어요: {0}", "Couldn't undo: {0}", "No se pudo deshacer: {0}", "元に戻せませんでした: {0}", "无法撤销：{0}"),
    # 새 탭에서 열기·탭 오른쪽 클릭 (1.24.0, 탐색기와 같음)
    ("pane.menu.openNewTab", "새 탭에서 열기", "Open in new tab", "Abrir en una pestaña nueva", "新しいタブで開く", "在新标签页中打开"),
    ("pane.tab.duplicate", "탭 복제", "Duplicate tab", "Duplicar pestaña", "タブを複製", "复制标签页"),
    ("pane.tab.closeThis", "탭 닫기", "Close tab", "Cerrar pestaña", "タブを閉じる", "关闭标签页"),
    ("pane.tab.closeOthers", "다른 탭 모두 닫기", "Close other tabs", "Cerrar las demás pestañas", "他のタブをすべて閉じる", "关闭其他标签页"),
    # 한쪽 창만 크게 볼 때 F5·F6·복사 단추 (1.23.0)
    ("ops.otherPaneHidden", "반대쪽 창이 접혀 있어요. [두 창으로 보기]를 누른 뒤 다시 해 주세요.", "The other pane is hidden. Click [Show both panes] and try again.", "El otro panel está oculto. Pulsa [Mostrar los dos paneles] y vuelve a intentarlo.", "反対側の画面が閉じています。[2 画面で表示] を押してからもう一度お試しください。", "另一侧窗格已收起。请点击 [显示两个窗格] 后再试。"),
    # 관리자 권한이 필요한 지우기·옮기기·복사 (1.21.4)
    ("admin.title", "관리자 권한이 필요해요", "Administrator permission needed", "Se necesita permiso de administrador", "管理者の権限が必要です", "需要管理员权限"),
    ("admin.ask.delete", "이것을 지우려면 관리자 권한이 필요해요.", "You need administrator permission to delete this.", "Necesitas permiso de administrador para eliminar esto.", "これを削除するには管理者の権限が必要です。", "删除此项需要管理员权限。"),
    ("admin.ask.move", "이것을 옮기려면 관리자 권한이 필요해요.", "You need administrator permission to move this.", "Necesitas permiso de administrador para mover esto.", "これを移動するには管理者の権限が必要です。", "移动此项需要管理员权限。"),
    ("admin.ask.copy", "이것을 복사하려면 관리자 권한이 필요해요.", "You need administrator permission to copy this.", "Necesitas permiso de administrador para copiar esto.", "これをコピーするには管理者の権限が必要です。", "复制此项需要管理员权限。"),
    ("admin.ask.how", "[계속]을 누르면 Windows가 관리자 권한을 한 번 더 물어봐요.", "Press [Continue] and Windows will ask for administrator permission once more.", "Pulsa [Continuar] y Windows pedirá el permiso de administrador una vez más.", "[続行] を押すと、Windows がもう一度管理者の権限を確認します。", "点击 [继续] 后，Windows 会再请求一次管理员权限。"),
    ("admin.continue", "계속", "Continue", "Continuar", "続行", "继续"),
    ("admin.denied", "관리자 권한을 받지 못해서 하지 않았어요. 회사 PC처럼 관리자 권한이 없으면 PC를 관리하는 분께 부탁해 주세요.", "Administrator permission wasn't given, so nothing was done. If you don't have administrator rights (on a work PC, for example), ask the person who manages the PC.", "No se dio el permiso de administrador, así que no se hizo nada. Si no tienes derechos de administrador (por ejemplo, en un PC del trabajo), pídeselo a quien administra el PC.", "管理者の権限がもらえなかったので、何もしませんでした。会社の PC のように管理者の権限がない場合は、PC の管理担当の方に頼んでください。", "没有获得管理员权限，所以什么也没做。如果你没有管理员权限（例如公司电脑），请联系管理这台电脑的人。"),
    ("admin.notStarted", "관리자 권한으로 시작하지 못했어요. 잠시 뒤 다시 해 보세요.", "Couldn't start with administrator permission. Please try again in a moment.", "No se pudo iniciar con permiso de administrador. Vuelve a intentarlo en un momento.", "管理者の権限で開始できませんでした。少したってからもう一度お試しください。", "无法以管理员权限开始。请稍后再试。"),
    ("ops.err.pathTooLong", '폴더가 너무 깊이 들어 있는 파일이 있어서 다 옮기지 못했어요. 폴더 이름을 짧게 바꾼 뒤 다시 해 주세요.', "Some files have paths that are too long, so not everything was moved.", "Algunos archivos tienen rutas demasiado largas, así que no se movió todo.", "パスが長すぎるファイルがあり、すべては移せませんでした。", "有些文件路径太长，未能全部移动。"),
    ("ops.workerCrashed", "Windows가 지우는 도중에 멈췄어요. Foldy는 괜찮아요. 일부는 이미 휴지통에 갔을 수 있으니 남은 것만 다시 해 보세요.", "Windows stopped partway through deleting. Foldy is fine. Some items may already be in the Recycle Bin, so try again for what's left.", "Windows se detuvo a mitad del borrado. Foldy sigue bien. Puede que algunos elementos ya estén en la papelera; vuelve a intentarlo con lo que quede.", "Windows が削除の途中で止まりました。Foldy は大丈夫です。一部はすでにごみ箱に入っているかもしれないので、残ったものだけもう一度お試しください。", "Windows 在删除过程中停止了。Foldy 没有问题。部分项目可能已移到回收站，请对剩下的再试一次。"),
    ("ops.job.deletePermanent", '{0} 완전히 지우기', '{0} delete for good', '{0} borrar para siempre', "{0} を完全に削除", "永久删除 {0}"),
    ("ops.job.fastDelete", "{0} 빨리 지우기", "Fast delete {0}", "Borrado rápido de {0}", "{0} を高速削除", "快速删除 {0}"),
    ("ops.more", "\n  … 외 {0:N0}개", "\n  … and {0:N0} more", "\n  … y {0:N0} más", "\n  … ほか {0:N0} 個", "\n  … 另外 {0:N0} 个"),
    ("ops.deleteList", '지울 것 {0:N0}개:\n{1}{2}\n\n정말 지울까요?', "{0:N0} items to delete:\n{1}{2}\n\nDelete them?", "{0:N0} elementos para eliminar:\n{1}{2}\n\n¿Eliminarlos?", "削除する項目 {0:N0} 個:\n{1}{2}\n\n本当に削除しますか?", "要删除的项目 {0:N0} 个：\n{1}{2}\n\n确定删除吗？"),
    ("ops.deletedN", "{0:N0}개 지웠어요", "{0:N0} deleted", "{0:N0} eliminados", "{0:N0} 個削除しました", "已删除 {0:N0} 个"),
    ("ops.deleteFailed", '{0:N0}개는 지우지 못했어요 (쓰고 있거나 지울 수 없게 막혀 있어요): {1}', "{0:N0} couldn't be deleted (in use or no permission): {1}", "{0:N0} no se pudieron eliminar (en uso o sin permiso): {1}", "{0:N0} 個は削除できませんでした (使用中か権限がありません): {1}", "{0:N0} 个无法删除（正在使用或没有权限）：{1}"),
    ("ops.deletedAll", "{0:N0}개를 지웠어요", "Deleted {0:N0}", "Se eliminaron {0:N0}", "{0:N0} 個を削除しました", "已删除 {0:N0} 个"),
    ("ops.deleteStopped", "중간에 멈췄어요. 이미 지운 {0:N0}개는 되살릴 수 없어요", "Stopped partway. The {0:N0} already deleted can't be restored", "Se detuvo a mitad. Los {0:N0} ya eliminados no se pueden recuperar", "途中で止めました。すでに削除した {0:N0} 個は戻せません", "已中途停止。已删除的 {0:N0} 个无法恢复"),
    ("ops.cantRename", '이름을 바꿀 수 없어요: {0}', "Can't rename: {0}", "No se puede cambiar el nombre: {0}", "名前を変更できません: {0}", "无法重命名：{0}"),
    ("ops.cantCreateFolder", '폴더를 만들 수 없어요: {0}', "Can't create the folder: {0}", "No se puede crear la carpeta: {0}", "フォルダーを作成できません: {0}", "无法创建文件夹：{0}"),
]


from cs_strings_sw import SW  # noqa: E402
CS = CS + SW
from cs_strings_cf import CF  # noqa: E402
CS = CS + CF
from cs_strings_b3 import B3  # noqa: E402
CS = CS + B3
from cs_strings_b4 import B4  # noqa: E402
CS = CS + B4
from cs_strings_folders import FOLDERS  # noqa: E402
CS = CS + FOLDERS
from cs_strings_pres import PRES  # noqa: E402
CS = CS + PRES
from cs_strings_core import CORE  # noqa: E402
CS = CS + CORE
from cs_strings_managed import MANAGED  # noqa: E402
CS = CS + MANAGED
from cs_strings_b7 import B7  # noqa: E402
CS = CS + B7
from cs_strings_up import UP  # noqa: E402
CS = CS + UP
from cs_strings_b8 import B8  # noqa: E402
CS = CS + B8
from cs_strings_demo import DEMO  # noqa: E402
CS = CS + DEMO
from cs_strings_demo2 import DEMO2  # noqa: E402
CS = CS + DEMO2
from cs_strings_rc1 import RC1  # noqa: E402
CS = CS + RC1
from cs_strings_rc2 import RC2  # noqa: E402
CS = CS + RC2
from cs_strings_secure import SECURE  # noqa: E402
CS = CS + SECURE
from cs_strings_bigorg import BIGORG  # noqa: E402
CS = CS + BIGORG
from cs_strings_dupkeep import DUPKEEP  # noqa: E402
CS = CS + DUPKEEP
from cs_strings_dlpick import DLPICK  # noqa: E402
CS = CS + DLPICK
from cs_strings_resume import RESUME  # noqa: E402
CS = CS + RESUME
from cs_strings_index import INDEX  # noqa: E402
CS = CS + INDEX
