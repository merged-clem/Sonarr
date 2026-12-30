import React, { PropsWithChildren } from 'react';
import QueueDetailsProvider from 'Activity/Queue/Details/QueueDetailsProvider';
import ImportStatusProvider from 'Episode/Status/ImportStatusProvider';
import { EpisodeFileContext } from 'EpisodeFile/EpisodeFileProvider';
import useEpisodeFiles from 'EpisodeFile/useEpisodeFiles';

function SeriesDetailsProvider({
  seriesId,
  children,
}: PropsWithChildren<{ seriesId: number }>) {
  const { data } = useEpisodeFiles({ seriesId });

  return (
    <QueueDetailsProvider seriesId={seriesId}>
      <EpisodeFileContext.Provider value={data}>
        <ImportStatusProvider seriesId={seriesId}>
          {children}
        </ImportStatusProvider>
      </EpisodeFileContext.Provider>
    </QueueDetailsProvider>
  );
}

export default SeriesDetailsProvider;
