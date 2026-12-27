import { DiffEditor, type DiffOnMount } from '@monaco-editor/react'
import { useUiPrefsStore } from '../../store/uiPrefsStore'
import { defineMonacoThemes, monacoThemeId } from '../../theme/monacoThemes'

interface Props {
  original: string
  modified: string
  /** Değişmeyen bölümleri katlar; şablonun tamamı karşılaştırılırken gerekir. */
  collapseUnchanged?: boolean
}

/** AI önerisinin salt okunur, yan yana farkı. */
export default function AiDiffView({ original, modified, collapseUnchanged = false }: Props) {
  const editorTheme = useUiPrefsStore(s => s.editorTheme)

  return (
    <DiffEditor
      height="100%"
      language="xml"
      theme={monacoThemeId(editorTheme)}
      beforeMount={defineMonacoThemes}
      onMount={disposeModelsAfterEditor}
      keepCurrentOriginalModel
      keepCurrentModifiedModel
      original={original}
      modified={modified}
      options={{
        readOnly: true,
        renderSideBySide: true,
        // Dar görünüme geçiş sol taraftaki satır sarmayı kalıcı olarak kapatıyor.
        useInlineViewWhenSpaceIsLimited: false,
        minimap: { enabled: false },
        fontSize: 13,
        originalEditable: false,
        scrollBeyondLastLine: false,
        hideUnchangedRegions: { enabled: collapseUnchanged },
        // GİB şablonlarında girinti ekran genişliğini aşar; sarmadan değişen metin görünmez.
        diffWordWrap: 'on',
        wrappingIndent: 'none',
      }}
    />
  )
}

/** Bileşen modelleri editörden önce atarsa Monaco kapanışta hata fırlatır; bu yüzden modeller editörden sonra atılır. */
const disposeModelsAfterEditor: DiffOnMount = (editor) => {
  const models = editor.getModel()
  editor.onDidDispose(() => setTimeout(() => {
    models?.original.dispose()
    models?.modified.dispose()
  }))
}
