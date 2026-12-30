import classNames from 'classnames';
import React from 'react';
import Label, { LabelProps } from 'Components/Label';
import translate from 'Utilities/String/translate';
import labelStyles from './Label.module.css';
import styles from './ProgressLabel.module.css';

interface ProgressLabelProps extends LabelProps {
  // Percent done, leave out when it isn't known
  progress?: number;
}

// A label that is filled up to the progress it states
function ProgressLabel({
  className = labelStyles.label,
  progress,
  children,
  ...otherProps
}: ProgressLabelProps) {
  if (progress === undefined) {
    return (
      <Label className={className} {...otherProps}>
        {children}
      </Label>
    );
  }

  return (
    <Label className={classNames(className, styles.chip)} {...otherProps}>
      {children}
      {/* After the text, so that screen readers say what it is the progress of first */}
      <span
        className={styles.track}
        role="progressbar"
        aria-label={translate('Progress')}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={progress}
      >
        <span
          className={progress > 0 ? styles.started : styles.fill}
          style={{ width: `${progress}%` }}
        />
      </span>
    </Label>
  );
}

export default ProgressLabel;
