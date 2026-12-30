import React, { useCallback, useState } from 'react';
import ProtocolLabel from 'Activity/Queue/ProtocolLabel';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import TableRow from 'Components/Table/TableRow';
import TagList from 'Components/TagList';
import { icons, kinds } from 'Helpers/Props';
import { useTagList } from 'Tags/useTags';
import { SelectStateInputProps } from 'typings/props';
import translate from 'Utilities/String/translate';
import IndexerTestResult from '../Testing/IndexerTestResult';
import { useIndexerTestRun } from '../Testing/indexerTestStore';
import useFormatWhen from '../Testing/useFormatWhen';
import {
  useIndexerTestActions,
  useIsIndexerTestRunning,
} from '../Testing/useIndexerTests';
import { useDeleteIndexer } from '../useIndexers';
import EditIndexerModal from './EditIndexerModal';
import FailDownloadsLabels from './FailDownloadsLabels';
import { IndexerRowData } from './sortIndexerRows';
import styles from './Indexer.module.css';

interface IndexerProps extends IndexerRowData {
  isSelected: boolean;
  onSelectedChange: (options: SelectStateInputProps) => void;
  onCloneIndexerPress: (id: number) => void;
}

function Indexer({
  indexer,
  result,
  status,
  failDownloads,
  isSelected,
  onSelectedChange,
  onCloneIndexerPress,
}: IndexerProps) {
  const {
    id,
    name,
    protocol,
    enableRss,
    enableAutomaticSearch,
    enableInteractiveSearch,
    tags,
    supportsRss,
    supportsSearch,
    priority,
  } = indexer;

  const tagList = useTagList();
  const { deleteIndexer } = useDeleteIndexer(id);
  const formatWhen = useFormatWhen();
  const { testIndexer } = useIndexerTestActions();
  const isRunning = useIsIndexerTestRunning();
  const isTesting = useIndexerTestRun(({ testing }) => !!testing[id]);

  const [isEditIndexerModalOpen, setIsEditIndexerModalOpen] = useState(false);
  const [isDeleteIndexerModalOpen, setIsDeleteIndexerModalOpen] =
    useState(false);

  const handleEditIndexerPress = useCallback(() => {
    setIsEditIndexerModalOpen(true);
  }, []);

  const handleEditIndexerModalClose = useCallback(() => {
    setIsEditIndexerModalOpen(false);
  }, []);

  const handleDeleteIndexerPress = useCallback(() => {
    setIsEditIndexerModalOpen(false);
    setIsDeleteIndexerModalOpen(true);
  }, []);

  const handleDeleteIndexerModalClose = useCallback(() => {
    setIsDeleteIndexerModalOpen(false);
  }, []);

  const handleConfirmDeleteIndexer = useCallback(() => {
    deleteIndexer();
  }, [deleteIndexer]);

  const handleCloneIndexerPress = useCallback(() => {
    onCloneIndexerPress(id);
  }, [id, onCloneIndexerPress]);

  const handleTestPress = useCallback(() => {
    testIndexer({ id, name });
  }, [id, name, testIndexer]);

  const uses = [
    supportsRss && enableRss ? 'Rss' : null,
    supportsSearch && enableAutomaticSearch ? 'Automatic' : null,
    supportsSearch && enableInteractiveSearch ? 'Interactive' : null,
  ].filter((use): use is string => !!use);

  return (
    <TableRow>
      <TableSelectCell
        id={id}
        isSelected={isSelected}
        onSelectedChange={onSelectedChange}
      />

      <TableRowCell className={styles.name}>
        <Link
          className={styles.nameLink}
          aria-label={translate('EditIndexerName', { name })}
          onPress={handleEditIndexerPress}
        >
          {name}
        </Link>

        <div className={styles.labels}>
          <ProtocolLabel protocol={protocol} />
        </div>

        {tags.length > 0 ? <TagList tags={tags} tagList={tagList} /> : null}
      </TableRowCell>

      <TableRowCell className={styles.usedFor}>
        <div className={styles.labels}>
          {uses.length ? (
            uses.map((use) => (
              <Label key={use} dot={false}>
                {translate(use)}
              </Label>
            ))
          ) : (
            <Label kind={kinds.DISABLED} outline={true}>
              {translate('Disabled')}
            </Label>
          )}
        </div>
      </TableRowCell>

      <TableRowCell className={styles.priority}>{priority}</TableRowCell>

      <TableRowCell>
        <IndexerTestResult indexerId={id} result={result} />
      </TableRowCell>

      <TableRowCell className={styles.sonarrStatus}>
        {status?.disabledTill ? (
          <>
            <Label kind={kinds.DANGER}>{translate('IndexerPaused')}</Label>
            <div>
              {translate('IndexerPausedUntil', {
                date: formatWhen(status.disabledTill),
              })}
            </div>
          </>
        ) : null}

        {status?.mostRecentFailure ? (
          <div className={styles.muted}>
            {translate('IndexerLastFailure', {
              date: formatWhen(status.mostRecentFailure),
            })}
          </div>
        ) : (
          <div className={styles.muted}>
            {translate('IndexerNoRecordedFailures')}
          </div>
        )}
      </TableRowCell>

      <TableRowCell className={styles.failDownloads}>
        <FailDownloadsLabels values={failDownloads} />
      </TableRowCell>

      <TableRowCell className={styles.actions}>
        <IconButton
          name={icons.TEST}
          title={translate('IndexerTestOne', { name })}
          aria-label={translate('IndexerTestOne', { name })}
          isSpinning={isTesting}
          isDisabled={isTesting || isRunning}
          onPress={handleTestPress}
        />

        <IconButton
          name={icons.CLONE}
          title={translate('CloneIndexer')}
          aria-label={translate('CloneIndexer')}
          onPress={handleCloneIndexerPress}
        />

        <EditIndexerModal
          id={id}
          isOpen={isEditIndexerModalOpen}
          onModalClose={handleEditIndexerModalClose}
          onDeleteIndexerPress={handleDeleteIndexerPress}
        />

        <ConfirmModal
          isOpen={isDeleteIndexerModalOpen}
          kind={kinds.DANGER}
          title={translate('DeleteIndexer')}
          message={translate('DeleteIndexerMessageText', { name })}
          confirmLabel={translate('Delete')}
          onConfirm={handleConfirmDeleteIndexer}
          onCancel={handleDeleteIndexerModalClose}
        />
      </TableRowCell>
    </TableRow>
  );
}

export default Indexer;
