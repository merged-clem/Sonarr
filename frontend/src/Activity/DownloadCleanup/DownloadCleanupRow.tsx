import React, { useCallback, useState } from 'react';
import Label from 'Components/Label';
import Button from 'Components/Link/Button';
import IconButton from 'Components/Link/IconButton';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import TableRow from 'Components/Table/TableRow';
import { icons, sizes } from 'Helpers/Props';
import { SelectStateInputProps } from 'typings/props';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import DownloadCleanupFileList from './DownloadCleanupFileList';
import { CleanupDownload, STATUSES } from './useDownloadCleanup';
import styles from './DownloadCleanupRow.module.css';

interface DownloadCleanupRowProps {
  download: CleanupDownload;
  isSelected: boolean;
  onSelectedChange: (change: SelectStateInputProps<string>) => void;
  onManualImportPress: (path: string) => void;
}

function DownloadCleanupRow({
  download,
  isSelected,
  onSelectedChange,
  onManualImportPress,
}: DownloadCleanupRowProps) {
  const { id, path, status, size, bytesFreed, canRemove, reasons, files } =
    download;
  const [isExpanded, setIsExpanded] = useState(false);
  const { kind, label, description } = STATUSES.find(
    (s) => s.status === status
  )!;
  const matches = files.filter((file) => file.libraryPath);

  const handleExpandPress = useCallback(
    () => setIsExpanded((value) => !value),
    []
  );

  const handleManualImportPress = useCallback(
    () => onManualImportPress(path),
    [path, onManualImportPress]
  );

  return (
    <TableRow>
      {canRemove ? (
        <TableSelectCell
          className={styles.select}
          id={id}
          isSelected={isSelected}
          onSelectedChange={onSelectedChange}
        />
      ) : (
        <TableRowCell />
      )}

      <TableRowCell className={styles.name}>
        <div className={styles.title}>
          <IconButton
            name={isExpanded ? icons.COLLAPSE : icons.EXPAND}
            title={translate('DownloadCleanupShowFiles')}
            aria-label={translate('DownloadCleanupShowFiles')}
            aria-expanded={isExpanded}
            onPress={handleExpandPress}
          />
          <span>{id}</span>
        </div>

        {reasons.map(({ reason, message }) => (
          <div key={reason} className={styles.reason}>
            {message}
          </div>
        ))}

        {isExpanded ? <DownloadCleanupFileList files={files} /> : null}
      </TableRowCell>

      <TableRowCell className={styles.status}>
        <Label kind={kind}>{label()}</Label>
        <div className={styles.description}>{description()}</div>
      </TableRowCell>

      <TableRowCell className={styles.match}>
        {matches.length ? matches[0].libraryPath : null}
        {matches.length > 1 ? (
          <div className={styles.description}>
            {translate('DownloadCleanupMoreFiles', {
              count: matches.length - 1,
            })}
          </div>
        ) : null}
      </TableRowCell>

      <TableRowCell className={styles.number}>{formatBytes(size)}</TableRowCell>

      <TableRowCell className={styles.number}>
        {canRemove ? formatBytes(bytesFreed) : '–'}
      </TableRowCell>

      <TableRowCell className={styles.actions}>
        {status === 'notInLibrary' ? (
          <Button size={sizes.SMALL} onPress={handleManualImportPress}>
            {translate('DownloadCleanupManualImport')}
          </Button>
        ) : null}
      </TableRowCell>
    </TableRow>
  );
}

export default DownloadCleanupRow;
