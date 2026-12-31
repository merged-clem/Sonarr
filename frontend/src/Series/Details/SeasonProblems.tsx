import React, { useCallback, useMemo, useState } from 'react';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import Episode from 'Episode/Episode';
import { useGetEpisodeStatus } from 'Episode/Status/ImportStatusProvider';
import StatusReasons, { StatusReasonItem } from 'Episode/Status/StatusReasons';
import padNumber from 'Utilities/Number/padNumber';
import translate from 'Utilities/String/translate';
import styles from './SeasonProblems.module.css';

const MAX_COLLAPSED = 5;

function getEpisodeRange(episodes: Episode[]) {
  const numbers = episodes.map((e) => e.episodeNumber).sort((a, b) => a - b);
  const ranges: number[][] = [];

  numbers.forEach((number) => {
    const last = ranges[ranges.length - 1];

    if (last && number === last[1] + 1) {
      last[1] = number;
    } else {
      ranges.push([number, number]);
    }
  });

  return ranges
    .map(([from, to]) =>
      from === to
        ? `E${padNumber(from, 2)}`
        : `E${padNumber(from, 2)}-E${padNumber(to, 2)}`
    )
    .join(', ');
}

function useSeasonProblems(episodes: Episode[]) {
  const getEpisodeStatus = useGetEpisodeStatus();

  return useMemo(() => {
    const problems = new Map<
      string,
      { reason: StatusReasonItem; episodes: Episode[] }
    >();
    const withImport = new Set<number>();
    let missingCount = 0;

    episodes.forEach((episode) => {
      const { isMissing, reasons } = getEpisodeStatus(episode);

      if (isMissing) {
        missingCount++;
      }

      reasons
        .filter((reason) => reason.isProblem || reason.isDownloadKnown)
        .forEach((reason) => {
          if (reason.importEpisodeId) {
            withImport.add(episode.id);
          }

          const problem = problems.get(reason.key);

          if (problem) {
            problem.episodes.push(episode);
          } else {
            problems.set(reason.key, { reason, episodes: [episode] });
          }
        });
    });

    const all = Array.from(problems.values())
      .sort((a, b) => a.episodes[0].episodeNumber - b.episodes[0].episodeNumber)
      .map(({ reason, episodes }) => ({
        ...reason,
        prefix: getEpisodeRange(episodes),
        // What is known about the download says more than that it was never imported
        isReplaced:
          reason.key.startsWith('history-') &&
          (!reason.messages.length || withImport.has(episodes[0].id)),
      }));
    const reasons = all.filter((reason) => !reason.isReplaced);

    return {
      missingCount,
      problemCount: all.filter((reason) => reason.isProblem).length,
      reasons,
      // The episode rows refer to the season for these
      packReasons: reasons.filter((reason) => (reason.episodeCount ?? 0) > 1),
    };
  }, [episodes, getEpisodeStatus]);
}

interface SeasonProblemsProps {
  episodes: Episode[];
}

export function SeasonProblemLabels({ episodes }: SeasonProblemsProps) {
  const { missingCount, problemCount } = useSeasonProblems(episodes);

  return (
    <>
      {missingCount ? (
        <Label className={styles.label} kind="warning" size="large">
          {translate('CountMissing', { count: missingCount })}
        </Label>
      ) : null}

      {problemCount ? (
        <Label className={styles.label} kind="danger" size="large">
          {problemCount === 1
            ? translate('OneProblem')
            : translate('CountProblems', { count: problemCount })}
        </Label>
      ) : null}
    </>
  );
}

function SeasonProblems({
  episodes,
  isExpanded = false,
}: SeasonProblemsProps & { isExpanded?: boolean }) {
  const { reasons, packReasons } = useSeasonProblems(episodes);
  const [isShowingAll, setIsShowingAll] = useState(false);

  const handleShowAllPress = useCallback(() => setIsShowingAll(true), []);

  // The episode rows show the rest when the season is expanded
  const items = isExpanded
    ? packReasons.filter((reason) => !reason.queueStatus?.isSaidByLabel)
    : reasons;

  if (!items.length) {
    return null;
  }

  const visibleItems = isShowingAll ? items : items.slice(0, MAX_COLLAPSED);
  const hiddenCount = items.length - visibleItems.length;

  return (
    <div className={styles.problems}>
      <StatusReasons reasons={visibleItems} />

      {hiddenCount ? (
        <Link className={styles.showAll} onPress={handleShowAllPress}>
          {translate('ShowCountMore', { count: hiddenCount })}
        </Link>
      ) : null}
    </div>
  );
}

export default SeasonProblems;
