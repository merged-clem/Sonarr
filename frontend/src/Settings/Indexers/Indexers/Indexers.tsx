import React, { useCallback, useState } from 'react';
import Alert from 'Components/Alert';
import Button from 'Components/Link/Button';
import PageSectionContent from 'Components/Page/PageSectionContent';
import Column from 'Components/Table/Column';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import { kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import { SelectedSchema } from 'Settings/useProviderSchema';
import { CheckInputChanged } from 'typings/inputs';
import { SelectStateInputProps } from 'typings/props';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import { getFailDownloads } from '../failDownloads';
import IndexerTestProgress from '../Testing/IndexerTestProgress';
import {
  getLastResult,
  useIndexerStatus,
  useIndexerTestActions,
  useIsIndexerTestRunning,
  useLastIndexerTestResults,
} from '../Testing/useIndexerTests';
import {
  setIndexerListSort,
  useIndexerListOptions,
} from '../useIndexerListOptionsStore';
import { useBulkEditIndexers, useSortedIndexers } from '../useIndexers';
import AddIndexerModal from './AddIndexerModal';
import { DisableIndexersModal } from './BulkIndexerModals';
import EditIndexerModal from './EditIndexerModal';
import FailDownloadsModal from './FailDownloadsModal';
import Indexer from './Indexer';
import sortIndexerRows, { IndexerRowData } from './sortIndexerRows';
import styles from './Indexers.module.css';

type FilterKey = 'all' | 'failing' | 'failDownloadsNotSet';

const FILTERS: {
  key: FilterKey;
  label: string;
  matches: (row: IndexerRowData) => boolean;
}[] = [
  { key: 'all', label: 'IndexerFilterAll', matches: () => true },
  {
    key: 'failing',
    label: 'IndexerFilterFailing',
    matches: (row) => row.isFailing,
  },
  {
    key: 'failDownloadsNotSet',
    label: 'IndexerFilterFailDownloadsNotSet',
    matches: (row) => row.failDownloads?.length === 0,
  },
];

const COLUMNS: Column[] = [
  {
    name: 'name',
    label: () => translate('Name'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'usedFor',
    label: () => translate('IndexerUsedFor'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'priority',
    label: () => translate('Priority'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'lastTest',
    label: () => translate('IndexerLastTest'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'sonarrStatus',
    label: () => translate('IndexerSonarrStatus'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'failDownloads',
    label: () => translate('IndexerFailDownloadsSetting'),
    isSortable: true,
    isVisible: true,
  },
  {
    name: 'actions',
    label: '',
    isVisible: true,
  },
];

interface FilterButtonProps {
  filterKey: FilterKey;
  isActive: boolean;
  label: string;
  onPress: (filterKey: FilterKey) => void;
}

function FilterButton({
  filterKey,
  isActive,
  label,
  onPress,
}: FilterButtonProps) {
  const handlePress = useCallback(
    () => onPress(filterKey),
    [filterKey, onPress]
  );

  return (
    <Button
      kind={isActive ? kinds.PRIMARY : kinds.DEFAULT}
      aria-pressed={isActive}
      onPress={handlePress}
    >
      {label}
    </Button>
  );
}

function Indexers() {
  const { isFetching, isFetched, data, error } = useSortedIndexers();
  const { sortKey, sortDirection } = useIndexerListOptions();
  const results = useLastIndexerTestResults();
  const statusById = useIndexerStatus();
  const { testIndexers } = useIndexerTestActions();
  const isTestRunning = useIsIndexerTestRunning();

  const [filterKey, setFilterKey] = useState<FilterKey>('all');
  const [selected, setSelected] = useState<ReadonlySet<number>>(new Set());
  const [isAddIndexerModalOpen, setIsAddIndexerModalOpen] = useState(false);
  const [isEditIndexerModalOpen, setIsEditIndexerModalOpen] = useState(false);
  const [isFailDownloadsModalOpen, setIsFailDownloadsModalOpen] =
    useState(false);
  const [isDisableModalOpen, setIsDisableModalOpen] = useState(false);
  const [cloneIndexerId, setCloneIndexerId] = useState<number | null>(null);
  const [selectedSchema, setSelectedSchema] = useState<
    SelectedSchema | undefined
  >(undefined);

  const clearSelection = useCallback(() => setSelected(new Set()), []);
  const { bulkEditIndexers, isSaving, bulkError } =
    useBulkEditIndexers(clearSelection);

  const rows: IndexerRowData[] = data.map((indexer) => {
    const result = getLastResult(results, indexer);
    const status = statusById.get(indexer.id);

    return {
      indexer,
      result,
      status,
      failDownloads: getFailDownloads(indexer),
      isFailing:
        result?.state === 'failed' ||
        result?.state === 'error' ||
        !!status?.disabledTill,
    };
  });

  const filter = FILTERS.find((f) => f.key === filterKey) ?? FILTERS[0];
  const items = sortIndexerRows(
    rows.filter(filter.matches),
    sortKey,
    sortDirection
  );

  // Rows that are filtered out are never part of the selection
  const selectedIndexers = items
    .map((row) => row.indexer)
    .filter((indexer) => selected.has(indexer.id));
  const selectedCount = selectedIndexers.length;

  const handleSelectedChange = useCallback(
    ({ id, value }: SelectStateInputProps) => {
      setSelected((current) => {
        if (current.has(id) === !!value) {
          return current;
        }

        const next = new Set(current);

        if (value) {
          next.add(id);
        } else {
          next.delete(id);
        }

        return next;
      });
    },
    []
  );

  const handleSelectAllChange = useCallback(
    ({ value }: CheckInputChanged) =>
      setSelected(
        new Set(value ? items.map((row) => row.indexer.id) : undefined)
      ),
    [items]
  );

  const handleSortPress = useCallback(
    (key: string, direction?: SortDirection) =>
      setIndexerListSort({ sortKey: key, sortDirection: direction }),
    []
  );

  const handleShowFailed = useCallback(() => setFilterKey('failing'), []);

  const handleSelectFailed = useCallback((ids: number[]) => {
    setFilterKey('failing');
    setSelected(new Set(ids));
  }, []);

  const handleTestSelectedPress = useCallback(() => {
    testIndexers(selectedIndexers);
  }, [selectedIndexers, testIndexers]);

  const handleBulkSave = useCallback(
    (payload: object) => {
      bulkEditIndexers({
        ids: selectedIndexers.map((indexer) => indexer.id),
        ...payload,
      });
    },
    [selectedIndexers, bulkEditIndexers]
  );

  const handleFailDownloadsSave = useCallback(
    (failDownloads: number[]) => handleBulkSave({ failDownloads }),
    [handleBulkSave]
  );

  const handleFailDownloadsPress = useCallback(
    () => setIsFailDownloadsModalOpen(true),
    []
  );

  const handleFailDownloadsModalClose = useCallback(
    () => setIsFailDownloadsModalOpen(false),
    []
  );

  const handleDisablePress = useCallback(() => setIsDisableModalOpen(true), []);

  const handleDisableModalClose = useCallback(
    () => setIsDisableModalOpen(false),
    []
  );

  const handleAddIndexerPress = useCallback(() => {
    setCloneIndexerId(null);
    setIsAddIndexerModalOpen(true);
  }, []);

  const handleCloneIndexerPress = useCallback((id: number) => {
    setCloneIndexerId(id);
    setIsEditIndexerModalOpen(true);
  }, []);

  const handleIndexerSelect = useCallback((selected: SelectedSchema) => {
    setSelectedSchema(selected);
    setIsAddIndexerModalOpen(false);
    setIsEditIndexerModalOpen(true);
  }, []);

  const handleAddIndexerModalClose = useCallback(() => {
    setIsAddIndexerModalOpen(false);
  }, []);

  const handleEditIndexerModalClose = useCallback(() => {
    setCloneIndexerId(null);
    setIsEditIndexerModalOpen(false);
  }, []);

  return (
    <PageSectionContent
      errorMessage={translate('IndexersLoadError')}
      error={error}
      isFetching={isFetching}
      isPopulated={isFetched}
    >
      <IndexerTestProgress
        onShowFailed={handleShowFailed}
        onSelectFailed={handleSelectFailed}
      />

      {bulkError ? (
        <Alert kind={kinds.DANGER}>
          {getErrorMessage(bulkError, translate('IndexerBulkEditFailed'))}
        </Alert>
      ) : null}

      <div className={styles.toolbar}>
        <div className={styles.group}>
          {FILTERS.map(({ key, label, matches }) => (
            <FilterButton
              key={key}
              filterKey={key}
              isActive={key === filterKey}
              label={translate(label, { count: rows.filter(matches).length })}
              onPress={setFilterKey}
            />
          ))}
        </div>

        <Button onPress={handleAddIndexerPress}>
          {translate('AddIndexer')}
        </Button>
      </div>

      {selectedCount ? (
        <div className={styles.selection}>
          <strong>
            {translate('CountIndexersSelected', { count: selectedCount })}
          </strong>

          <div className={styles.group}>
            <Button
              isDisabled={isTestRunning}
              onPress={handleTestSelectedPress}
            >
              {translate('Test')}
            </Button>

            <Button isDisabled={isSaving} onPress={handleFailDownloadsPress}>
              {translate('SetFailDownloads')}
            </Button>

            <Button
              kind={kinds.DANGER}
              isDisabled={isSaving}
              onPress={handleDisablePress}
            >
              {translate('DisableIndexers')}
            </Button>
          </div>
        </div>
      ) : null}

      {items.length ? (
        <Table
          columns={COLUMNS}
          selectAll={true}
          allSelected={selectedCount === items.length}
          allUnselected={!selectedCount}
          sortKey={sortKey}
          sortDirection={sortDirection}
          onSortPress={handleSortPress}
          onSelectAllChange={handleSelectAllChange}
        >
          <TableBody>
            {items.map((row) => (
              <Indexer
                key={row.indexer.id}
                {...row}
                isSelected={selected.has(row.indexer.id)}
                onSelectedChange={handleSelectedChange}
                onCloneIndexerPress={handleCloneIndexerPress}
              />
            ))}
          </TableBody>
        </Table>
      ) : (
        <p className={styles.empty}>
          {translate(
            data.length ? 'IndexerFilterNoMatches' : 'NoIndexersFound'
          )}
        </p>
      )}

      <AddIndexerModal
        isOpen={isAddIndexerModalOpen}
        onIndexerSelect={handleIndexerSelect}
        onModalClose={handleAddIndexerModalClose}
      />

      <EditIndexerModal
        isOpen={isEditIndexerModalOpen}
        cloneId={cloneIndexerId ?? undefined}
        selectedSchema={selectedSchema}
        onModalClose={handleEditIndexerModalClose}
      />

      <FailDownloadsModal
        isOpen={isFailDownloadsModalOpen}
        count={selectedCount}
        onSave={handleFailDownloadsSave}
        onModalClose={handleFailDownloadsModalClose}
      />

      <DisableIndexersModal
        isOpen={isDisableModalOpen}
        indexers={selectedIndexers}
        onSave={handleBulkSave}
        onModalClose={handleDisableModalClose}
      />
    </PageSectionContent>
  );
}

export default Indexers;
