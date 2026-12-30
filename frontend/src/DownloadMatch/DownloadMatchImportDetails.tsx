import React from 'react';
import Label from 'Components/Label';
import TableRow from 'Components/Table/TableRow';
import { kinds } from 'Helpers/Props';
import InteractiveImport from 'InteractiveImport/InteractiveImport';
import translate from 'Utilities/String/translate';
import { DownloadMatchConfidence } from './useDownloadMatch';
import styles from './DownloadMatchImportDetails.module.css';

const CONFIDENCES: Record<
  DownloadMatchConfidence,
  { kind: 'success' | 'info' | 'warning'; label: () => string }
> = {
  certain: {
    kind: kinds.SUCCESS,
    label: () => translate('DownloadMatchConfidenceCertain'),
  },
  likely: {
    kind: kinds.INFO,
    label: () => translate('DownloadMatchConfidenceLikely'),
  },
  uncertain: {
    kind: kinds.WARNING,
    label: () => translate('DownloadMatchConfidenceUncertain'),
  },
};

interface DownloadMatchImportDetailsProps {
  item: InteractiveImport;
  columnCount: number;
}

// Row below a file with why it's thought to be the episode, and what speaks against importing it
function DownloadMatchImportDetails({
  item: { downloadMatch, rejections },
  columnCount,
}: DownloadMatchImportDetailsProps) {
  if (!downloadMatch) {
    return null;
  }

  const { confidence, evidence, cautions, isEdited } = downloadMatch;
  const { kind, label } = CONFIDENCES[confidence];

  return (
    <TableRow>
      <td className={styles.cell} colSpan={columnCount}>
        {isEdited ? (
          translate('DownloadMatchEdited')
        ) : (
          <>
            <Label kind={kind}>{label()}</Label> {evidence}
            {cautions.map((caution) => (
              <div key={caution} className={styles.caution}>
                {caution}
              </div>
            ))}
          </>
        )}

        {rejections.map(({ message }) => (
          <div key={message} className={styles.rejection}>
            {message}
          </div>
        ))}
      </td>
    </TableRow>
  );
}

export default DownloadMatchImportDetails;
