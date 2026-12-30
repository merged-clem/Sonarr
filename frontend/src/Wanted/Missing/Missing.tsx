import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { SelectProvider, useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Alert from 'Components/Alert';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import FilterMenu from 'Components/Menu/FilterMenu';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageHeading from 'Components/Page/PageHeading';
import PageMessage from 'Components/Page/PageMessage';
import { OverflowDivider } from 'Components/Page/Toolbar/Overflow';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import PageToolbarSeparator from 'Components/Page/Toolbar/PageToolbarSeparator';
import PageToolbarSpacer from 'Components/Page/Toolbar/PageToolbarSpacer';
import ToolbarItem from 'Components/Page/Toolbar/ToolbarItem';
import Table from 'Components/Table/Table';
import TableBody from 'Components/Table/TableBody';
import TableOptionsModal from 'Components/Table/TableOptions/TableOptionsModal';
import TablePager from 'Components/Table/TablePager';
import DownloadMatchPanel from 'DownloadMatch/DownloadMatchPanel';
import { DownloadMatchState } from 'DownloadMatch/useDownloadMatch';
import Episode from 'Episode/Episode';
import {
  isOnlyInQueue,
  MISSING_STATUSES,
} from 'Episode/Status/episodeDisplayStatus';
import EpisodeStatusReasonsRow from 'Episode/Status/EpisodeStatusReasonsRow';
import { EpisodesStatusProvider } from 'Episode/Status/ImportStatusProvider';
import { useToggleEpisodesMonitored } from 'Episode/useEpisode';
import { useCustomFiltersList } from 'Filters/useCustomFilters';
import { align, icons, kinds } from 'Helpers/Props';
import { SortDirection } from 'Helpers/Props/sortDirections';
import InteractiveImportModal from 'InteractiveImport/InteractiveImportModal';
import { CheckInputChanged } from 'typings/inputs';
import { TableOptionsChangePayload } from 'typings/Table';
import selectUniqueIds from 'Utilities/Object/selectUniqueIds';
import {
  registerPagePopulator,
  unregisterPagePopulator,
} from 'Utilities/pagePopulator';
import translate from 'Utilities/String/translate';
import toWantedSearchCommandBody from 'Wanted/toWantedSearchCommandBody';
import WantedFilterBar from 'Wanted/WantedFilterBar';
import { getMonitoredMode, hasWantedFilters } from 'Wanted/wantedFilters';
import MissingFilterModal from './MissingFilterModal';
import {
  setMissingFilter,
  setMissingOptions,
  setMissingSort,
  useMissingOptions,
} from './missingOptionsStore';
import MissingRow from './MissingRow';
import useMissing, { useFilters } from './useMissing';

function MissingContent() {
  const executeCommand = useExecuteCommand();

  const {
    records,
    totalPages,
    totalRecords,
    error,
    isFetching,
    isLoading,
    page,
    goToPage,
    refetch,
    filters: activeFilters,
  } = useMissing();

  const {
    columns,
    pageSize,
    sortKey,
    sortDirection,
    selectedFilterKey,
    quickFilters,
  } = useMissingOptions();

  const filters = useFilters();
  const customFilters = useCustomFiltersList('wanted.missing');

  const isSearchingForAllEpisodes = useCommandExecuting(
    CommandNames.MissingEpisodeSearch
  );
  const isSearchingForSelectedEpisodes = useCommandExecuting(
    CommandNames.EpisodeSearch
  );

  const {
    allSelected,
    allUnselected,
    anySelected,
    getSelectedIds,
    selectAll,
    unselectAll,
    useSelectedIds,
  } = useSelect<Episode>();

  const [isConfirmSearchAllModalOpen, setIsConfirmSearchAllModalOpen] =
    useState(false);

  const [isInteractiveImportModalOpen, setIsInteractiveImportModalOpen] =
    useState(false);

  const { toggleEpisodesMonitored, isToggling } = useToggleEpisodesMonitored([
    '/wanted/missing',
  ]);

  const selectedIds = useSelectedIds();
  const monitoredMode = getMonitoredMode(activeFilters);
  const isShowingMonitored =
    monitoredMode === 'all'
      ? !selectedIds.length ||
        records.some((r) => r.monitored && selectedIds.includes(r.id))
      : monitoredMode === 'monitored';
  const isSearchingForEpisodes =
    isSearchingForAllEpisodes || isSearchingForSelectedEpisodes;

  const episodeIds = useMemo(() => {
    return selectUniqueIds<Episode, number>(records, 'id');
  }, [records]);

  const handleSelectAllChange = useCallback(
    ({ value }: CheckInputChanged) => {
      if (value) {
        selectAll();
      } else {
        unselectAll();
      }
    },
    [selectAll, unselectAll]
  );

  const handleSearchSelectedPress = useCallback(() => {
    executeCommand(
      {
        name: CommandNames.EpisodeSearch,
        episodeIds: getSelectedIds(),
      },
      () => {
        refetch();
      }
    );
  }, [getSelectedIds, executeCommand, refetch]);

  const handleSearchAllPress = useCallback(() => {
    setIsConfirmSearchAllModalOpen(true);
  }, []);

  const handleConfirmSearchAllMissingModalClose = useCallback(() => {
    setIsConfirmSearchAllModalOpen(false);
  }, []);

  const handleSearchAllMissingConfirmed = useCallback(() => {
    executeCommand(
      toWantedSearchCommandBody(
        CommandNames.MissingEpisodeSearch,
        activeFilters
      ),
      () => {
        refetch();
      }
    );

    setIsConfirmSearchAllModalOpen(false);
  }, [activeFilters, executeCommand, refetch]);

  const handleToggleSelectedPress = useCallback(() => {
    toggleEpisodesMonitored({
      episodeIds: getSelectedIds(),
      monitored: !isShowingMonitored,
    });
  }, [isShowingMonitored, getSelectedIds, toggleEpisodesMonitored]);

  const handleInteractiveImportPress = useCallback(() => {
    setIsInteractiveImportModalOpen(true);
  }, []);

  const handleInteractiveImportModalClose = useCallback(() => {
    setIsInteractiveImportModalOpen(false);
  }, []);

  const handleFilterSelect = useCallback((filterKey: number | string) => {
    setMissingFilter({ selectedFilterKey: filterKey, quickFilters: null });
  }, []);

  // The result is for every episode without a file, so other filters would hide some of it
  const handleDownloadMatchFilterPress = useCallback(
    (downloadMatches: DownloadMatchState[]) => {
      setMissingFilter({ quickFilters: null });
      setMissingFilter({ quickFilters: { downloadMatches, monitored: 'all' } });
    },
    []
  );

  const handleSortPress = useCallback(
    (sortKey: string, sortDirection?: SortDirection) => {
      setMissingSort({
        sortKey,
        sortDirection,
      });
      goToPage(1);
    },
    [goToPage]
  );

  const handleTableOptionChange = useCallback(
    (payload: TableOptionsChangePayload) => {
      setMissingOptions(payload);

      if (payload.pageSize) {
        goToPage(1);
      }
    },
    [goToPage]
  );

  const [isTableOptionsModalOpen, setIsTableOptionsModalOpen] = useState(false);

  const handleTableOptionsPress = useCallback(() => {
    setIsTableOptionsModalOpen(true);
  }, []);

  const handleTableOptionsModalClose = useCallback(() => {
    setIsTableOptionsModalOpen(false);
  }, []);

  useEffect(() => {
    const repopulate = () => {
      refetch();
    };

    registerPagePopulator(repopulate, [
      'seriesUpdated',
      'episodeFileUpdated',
      'episodeFileDeleted',
    ]);

    return () => {
      unregisterPagePopulator(repopulate);
    };
  }, [refetch]);

  return (
    <EpisodesStatusProvider episodeIds={episodeIds}>
      <PageContent title={translate('Missing')}>
        <PageToolbar>
          <ToolbarItem
            id="search"
            priority={1}
            groupId="left-a"
            label={
              anySelected ? translate('SearchSelected') : translate('SearchAll')
            }
            iconName={icons.SEARCH}
            isDisabled={
              isSearchingForEpisodes ||
              (!anySelected &&
                (quickFilters.inQueue === true ||
                  isOnlyInQueue(quickFilters.statuses, false)))
            }
            isSpinning={isSearchingForEpisodes}
            onPress={
              anySelected ? handleSearchSelectedPress : handleSearchAllPress
            }
          />

          <OverflowDivider groupId="left-a">
            <PageToolbarSeparator />
          </OverflowDivider>

          <ToolbarItem
            id="toggle-monitored"
            priority={1}
            groupId="left-b"
            label={
              isShowingMonitored
                ? translate('UnmonitorSelected')
                : translate('MonitorSelected')
            }
            iconName={icons.MONITORED}
            isDisabled={!anySelected}
            isSpinning={isToggling}
            onPress={handleToggleSelectedPress}
          />

          <OverflowDivider groupId="left-b">
            <PageToolbarSeparator />
          </OverflowDivider>

          <ToolbarItem
            id="manual-import"
            priority={1}
            groupId="left-c"
            label={translate('ManualImport')}
            iconName={icons.INTERACTIVE}
            onPress={handleInteractiveImportPress}
          />

          <PageToolbarSpacer />

          <ToolbarItem
            id="options"
            priority={2}
            groupId="right"
            label={translate('Options')}
            iconName={icons.TABLE}
            onPress={handleTableOptionsPress}
          />

          <ToolbarItem id="filter" pinned={true}>
            <FilterMenu
              alignMenu={align.RIGHT}
              selectedFilterKey={selectedFilterKey}
              filters={filters}
              customFilters={customFilters}
              filterModalConnectorComponent={MissingFilterModal}
              onFilterSelect={handleFilterSelect}
            />
          </ToolbarItem>
        </PageToolbar>

        <PageContentBody>
          <PageHeading
            scope={translate('Wanted')}
            title={translate('Missing')}
          />

          <DownloadMatchPanel onFilterPress={handleDownloadMatchFilterPress} />

          <WantedFilterBar
            selectedFilterKey={selectedFilterKey}
            quickFilters={quickFilters}
            activeFilters={activeFilters}
            filters={filters}
            customFilters={customFilters}
            statuses={MISSING_STATUSES}
            showDownloadMatches={true}
            onChange={setMissingFilter}
          />

          {isFetching && isLoading ? <LoadingIndicator /> : null}

          {!isFetching && error ? (
            <Alert kind={kinds.DANGER}>{translate('MissingLoadError')}</Alert>
          ) : null}

          {!isLoading && !error && !records.length ? (
            <PageMessage>
              {hasWantedFilters({ selectedFilterKey, quickFilters })
                ? translate('AllResultsAreHiddenByTheAppliedFilter')
                : translate('MissingNoItems')}
            </PageMessage>
          ) : null}

          {!isLoading && !error && !!records.length ? (
            <div>
              <Table
                selectAll={true}
                allSelected={allSelected}
                allUnselected={allUnselected}
                columns={columns}
                pageSize={pageSize}
                sortKey={sortKey}
                sortDirection={sortDirection}
                onTableOptionChange={handleTableOptionChange}
                onSelectAllChange={handleSelectAllChange}
                onSortPress={handleSortPress}
              >
                <TableBody>
                  {records.map((item) => {
                    return (
                      <React.Fragment key={item.id}>
                        <MissingRow columns={columns} {...item} />

                        <EpisodeStatusReasonsRow
                          episodeId={item.id}
                          episodeEntity="wanted.missing"
                          columns={columns}
                          hasSelectColumn={true}
                        />
                      </React.Fragment>
                    );
                  })}
                </TableBody>
              </Table>

              <TablePager
                page={page}
                totalPages={totalPages}
                totalRecords={totalRecords}
                isFetching={isFetching}
                onPageSelect={goToPage}
              />

              <ConfirmModal
                isOpen={isConfirmSearchAllModalOpen}
                kind={kinds.DANGER}
                title={translate('SearchForAllMissingEpisodes')}
                message={
                  <div>
                    <div>
                      {translate(
                        'SearchForAllMissingEpisodesConfirmationCount',
                        {
                          totalRecords,
                        }
                      )}
                    </div>
                    <div>{translate('MassSearchCancelWarning')}</div>
                  </div>
                }
                confirmLabel={translate('Search')}
                onConfirm={handleSearchAllMissingConfirmed}
                onCancel={handleConfirmSearchAllMissingModalClose}
              />
            </div>
          ) : null}
        </PageContentBody>

        <InteractiveImportModal
          isOpen={isInteractiveImportModalOpen}
          onModalClose={handleInteractiveImportModalClose}
        />

        <TableOptionsModal
          isOpen={isTableOptionsModalOpen}
          columns={columns}
          pageSize={pageSize}
          onTableOptionChange={handleTableOptionChange}
          onModalClose={handleTableOptionsModalClose}
        />
      </PageContent>
    </EpisodesStatusProvider>
  );
}

function Missing() {
  const { records } = useMissing();

  return (
    <SelectProvider<Episode> items={records}>
      <MissingContent />
    </SelectProvider>
  );
}

export default Missing;
