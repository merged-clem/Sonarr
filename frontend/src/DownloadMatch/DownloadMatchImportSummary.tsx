import React from 'react';
import Alert from 'Components/Alert';
import { kinds } from 'Helpers/Props';
import ImportMode from 'InteractiveImport/ImportMode';
import InteractiveImport from 'InteractiveImport/InteractiveImport';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import styles from './DownloadMatchImportSummary.module.css';

interface DownloadMatchImportSummaryProps {
  items: InteractiveImport[];
  importMode: ImportMode;
}

// What pressing Import does to the selected files on disk
function DownloadMatchImportSummary({
  items,
  importMode,
}: DownloadMatchImportSummaryProps) {
  const isMoving = importMode === 'move';
  const seeding = items.filter((item) => item.downloadMatch?.isSeeding);
  const linked = items.filter(
    (item) => item.downloadMatch?.copyMode === 'hardLink'
  );
  const copied = items.filter(
    (item) => item.downloadMatch?.copyMode === 'copy'
  );
  const clients = new Set(seeding.map((i) => i.downloadMatch?.clientName));

  return (
    <Alert
      className={styles.summary}
      kind={isMoving && seeding.length ? kinds.DANGER : kinds.INFO}
    >
      {items.length ? null : (
        <div>{translate('DownloadMatchNothingSelected')}</div>
      )}

      {isMoving && items.length ? (
        <div>
          {translate('DownloadMatchMoveEffect', { count: items.length })}
        </div>
      ) : null}

      {isMoving && seeding.length ? (
        <div>
          {translate('DownloadMatchMoveSeeding', {
            count: seeding.length,
            clients: [...clients].join(', '),
          })}
        </div>
      ) : null}

      {!isMoving && linked.length ? (
        <div>
          {translate('DownloadMatchHardlinkEffect', { count: linked.length })}
        </div>
      ) : null}

      {!isMoving && copied.length ? (
        <div>
          {translate('DownloadMatchCopyEffect', {
            count: copied.length,
            size: formatBytes(copied.reduce((sum, { size }) => sum + size, 0)),
          })}
        </div>
      ) : null}

      <div>{translate('DownloadMatchPreselected')}</div>
    </Alert>
  );
}

export default DownloadMatchImportSummary;
