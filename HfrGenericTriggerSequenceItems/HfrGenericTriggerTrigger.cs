using Newtonsoft.Json;
using NINA.Core.Model;
using NINA.Core.Utility.Notification;
using NINA.Sequencer.Container;
using NINA.Sequencer.Container.ExecutionStrategy;
using NINA.Sequencer.SequenceItem;
using NINA.Sequencer.Trigger;
using NINA.WPF.Base.Interfaces.ViewModel;
using NINA.WPF.Base.Model;
using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AstroGeekRob.NINA.HfrGenericTrigger.HfrGenericTriggerTestCategory {
    /// <summary>
    /// This Class shows the basic principle on how to add a new Sequence Trigger to the N.I.N.A. sequencer via the plugin interface
    /// For ease of use this class inherits the abstract SequenceTrigger which already handles most of the running logic, like logging, exception handling etc.
    /// A complete custom implementation by just implementing ISequenceTrigger is possible too
    /// The following MetaData can be set to drive the initial values
    /// --> Name - The name that will be displayed for the item
    /// --> Description - a brief summary of what the item is doing. It will be displayed as a tooltip on mouseover in the application
    /// --> Icon - a string to the key value of a Geometry inside N.I.N.A.'s geometry resources
    ///
    /// If the item has some preconditions that should be validated, it shall also extend the IValidatable interface and add the validation logic accordingly.
    /// </summary>
    [ExportMetadata("Name", "Hfr Generic Trigger")]
    [ExportMetadata("Description", "This trigger will allow you to add any control within a HFR change trigger")]
    [ExportMetadata("Icon", "AstroGeekRobLogo")]
    [ExportMetadata("Category", "AstroGeekRob Plugins")]
    [Export(typeof(ISequenceTrigger))]
    [JsonObject(MemberSerialization.OptIn)]
    public class HfrGenericTriggerTrigger : SequenceContainer, ISequenceTrigger {
        private IExecutionStrategy executionStrategy;
        private IImageHistoryVM imageHistoryVM;

        private ImageHistoryPoint? lastProcessedImage;
        private List<ImageHistoryPoint> ImageHistory =>
            this.imageHistoryVM.ImageHistory == null ? [] : imageHistoryVM.ImageHistory;

        [ExportMetadata("Name", "HFR Increase % Threshold")]
        private int HfrThresholdPercent = 20;

        [ExportMetadata("Name", "Sample Size (Frames)")]
        public int SampleSize { get; set; } = 3;

        public bool AllowMultiplePerSet => false;


        /// <summary>
        /// The constructor marked with [ImportingConstructor] will be used to import and construct the object
        /// General device interfaces can be added to the constructor parameters and will be automatically injected on instantiation by the plugin loader
        /// </summary>
        [ImportingConstructor]
        public HfrGenericTriggerTrigger(
            IExecutionStrategy strategy,
            IImageHistoryVM imageHistoryVM) : base(strategy) {
            this.executionStrategy = strategy;
            this.imageHistoryVM = imageHistoryVM;
        }

        public override object Clone() {
            var obj =  new HfrGenericTriggerTrigger(this.executionStrategy, this.imageHistoryVM) {
                Icon = Icon,
                Name = Name,
                Category = Category,
                Description = Description,

                HfrThresholdPercent = this.HfrThresholdPercent,
                SampleSize = this.SampleSize
            };

            if (this.Items != null) {
                foreach (var item in this.Items) {
                    obj.Items.Add((ISequenceItem)item.Clone());
                }
            }

            return obj;
        }

        /// <summary>
        /// This string will be used for logging
        /// </summary>
        /// <returns></returns>
        public override string ToString() {
            return $"Category: {Category}, Item: {nameof(HfrGenericTriggerTrigger)}";
        }

        public async Task Run(ISequenceContainer context, IProgress<ApplicationStatus> progress, CancellationToken token) {
            await base.Run(progress, token);
        }

        public bool ShouldTrigger(ISequenceItem previousItem, ISequenceItem nextItem) {
            if (ImageHistory.Count < 2) return false;

            var lastImage = ImageHistory[^1];
            if (lastProcessedImage == lastImage) return false;

            var framesToTake =
                ImageHistory.Count < 11 ?
                ImageHistory.Count - 1 :
                this.SampleSize;

            var previousHfrValues =
                ImageHistory.Skip(ImageHistory.Count - 1 - framesToTake)
                                        .Take(framesToTake)
                                        .Select(q => q.HFR)
                                        .Where(hfr => hfr > 0)
                                        .ToArray();

            if (previousHfrValues.Length == 0) return false;

            var lastHfrValue = lastImage.HFR;

            var averageHfr = this.FilteredAverage(previousHfrValues);

            var percentageChange = 100.0 * (lastHfrValue - averageHfr) / averageHfr;

            if (percentageChange > HfrThresholdPercent) {
                this.lastProcessedImage = lastImage;
                return true;
            } else {
                return false;
            }


        }

        public bool ShouldTriggerAfter(ISequenceItem previousItem, ISequenceItem nextItem) {
            return false;
        }



        private double FilteredAverage(double[] numbers) {
            // 1. Sort the data to find percentiles
            var sorted = numbers.OrderBy(x => x).ToList();
            int count = sorted.Count;

            // 2. Find Q1 (25th percentile) and Q3 (75th percentile)
            // (This indexing is a standard, practical approximation for datasets)
            double q1 = sorted[(int)(count * 0.25)];
            double q3 = sorted[(int)(count * 0.75)];
            double iqr = q3 - q1;

            // 3. Establish Tukey's Fences (1.5 is standard, 3.0 is for extreme outliers)
            double lowerFence = q1 - (1.5 * iqr);
            double upperFence = q3 + (1.5 * iqr);

            // 4. Filter out the noise and average the rest
            var cleanNumbers = numbers.Where(x => x >= lowerFence && x <= upperFence).ToList();
            double cleanAverage = cleanNumbers.Average();

            // Output the results
            Console.WriteLine($"Original Average: {numbers.Average():F2}"); // 83.17
            Console.WriteLine($"Filtered Average: {cleanAverage:F2}");     // 99.00
            Console.WriteLine($"Excluded items: {string.Join(", ", numbers.Except(cleanNumbers))}"); // 4

            return cleanAverage;
        }
    }
}