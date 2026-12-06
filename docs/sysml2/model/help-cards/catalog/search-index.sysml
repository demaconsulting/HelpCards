package HelpCards_SearchIndex {
    private import SoftwareItemMetadata::*;
    private import HelpCards_CatalogData::*;
    private import HelpCards_HelpCard::*;

    part def SearchIndex {
        doc /* Ranks the visible cards of a catalog for a query and finds the names closest to a word that was not found: it normalizes text to Unicode form KC and splits it by scalar value into lower-case tokens, drops English stop words from the query and stems the query and the cards by light English rules for English and neutral catalogs, scores each query token by the best of eight fields (the six metadata fields above the headings and the body text) with exact and prefix weights looked up by binary search in sorted token arrays, counts a query word that at least five cards and more than half of the cards of the catalog carry as common, with a quarter of the weight (unless every query word is common), adds a coverage bonus in proportion to the weighted share of the query words that matched and a bonus for the whole query, marks a result weak when no query word that is not common matched a metadata field, orders the results by score, depth, and id, the weak mark being a label that never changes the order, marks every result below the first weak one weak so the strong results are the run at the top, and suggests candidates, and whole cards for a failed path (by name and alias against the failing segment and by id against the typed path), exact matches first, then the names that the word starts when it completes to at most three, then by case-insensitive Levenshtein distance. The class is partial: the index and the scoring, the stop words and stemming, and the suggestions. It is built once per frozen data on first use and then only read. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.HelpCards/Catalog/SearchIndex.cs",
                "src/DemaConsulting.HelpCards/Catalog/SearchIndex.Stemming.cs",
                "src/DemaConsulting.HelpCards/Catalog/SearchIndex.Suggest.cs"
            );
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Catalog/SearchIndexTests.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/GoldenFiles.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/RankingReport.cs"
            );
            designFiles = ("docs/design/help-cards/catalog/search-index.md");
            verificationFiles = ("docs/verification/help-cards/catalog/search-index.md");
            requirementFiles = ("docs/reqstream/help-cards/catalog/search-index.yaml");
        }

        // The index is built from the frozen data and scores the cards of the data.
        dependency readsData from SearchIndex to CatalogData;
        dependency scoresCards from SearchIndex to HelpCard;
    }
}
