import classNames from 'classnames';
import React from 'react';
import Icon from 'Components/Icon';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import { QueueItemStatus } from './getQueueItemStatus';
import styles from './DownloadStageBar.module.css';

type DownloadStageBarProps = Pick<
  QueueItemStatus,
  'kind' | 'isProblem' | 'progress'
> & {
  stage: NonNullable<QueueItemStatus['stage']>;
};

// One segment per stage, with the name of the current one in words
function DownloadStageBar({
  stage: { stages, current },
  kind,
  isProblem,
  progress,
}: DownloadStageBarProps) {
  const currentIndex = stages.indexOf(current);
  const caption = translate(
    isProblem ? 'DownloadStageStuck' : 'DownloadStageCurrent',
    {
      stage: translate(`DownloadStage${current}`),
      number: currentIndex + 1,
      total: stages.length,
    }
  );

  return (
    <span
      className={classNames(styles.stages, styles[kind])}
      role="img"
      aria-label={progress === undefined ? caption : `${caption}, ${progress}%`}
    >
      <span className={styles.bar}>
        {stages.map((name, index) => {
          if (index !== currentIndex || name === 'Done') {
            return (
              <span
                key={name}
                className={index <= currentIndex ? styles.passed : styles.ahead}
              />
            );
          }

          return (
            <span
              key={name}
              className={isProblem ? styles.stuck : styles.current}
            >
              {progress === undefined ? null : (
                <span
                  className={styles.fill}
                  style={{ width: `${progress}%` }}
                />
              )}
            </span>
          );
        })}
      </span>

      <span className={styles.caption}>
        {isProblem ? (
          <Icon className={styles.icon} name={icons.WARNING} size={11} />
        ) : null}
        {caption}
      </span>
    </span>
  );
}

export default DownloadStageBar;
