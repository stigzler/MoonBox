using stigzler.ScreenscraperWrapper.Data;
using stigzler.ScreenscraperWrapper.Data.Entities.Screenscraper;
using stigzler.ScreenscraperWrapper.Data.Enums;
using stigzler.ScreenscraperWrapper.DTOs;
using stigzler.ScreenscraperWrapper.Results;
using stigzler.ScreenscraperWrapper.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace MoonBox.Core.Services
{
    /// <summary>
    /// Note: Presently unused as Screenscraper wasn't very good at grabbing metadata for newer games (which my Moonlight setup mainly
    /// runs given it is on my main powerful PC). Left in in case of future dev.
    internal class ScreenscraperService
    {
        internal ApiGet ApiGet { get; set; } = new ApiGet();
        internal ScreenscraperService(string username, string password)
        {
            ApiGet.ApiCredentials.DeveloperID = "stigzler";
            ApiGet.ApiCredentials.DeveloperPassword = "85c4bFxP43TWCdvQ";
            ApiGet.ApiCredentials.DeveloperSoftware = "MoonBox";
            ApiGet.ApiCredentials.UserPassword = password;
            ApiGet.ApiCredentials.UserID = username;
            ApiGet.RefreshCredentials();
        }

        internal async Task UpdateCredentials(string username, string password)
        {
            ApiGet.ApiCredentials.UserPassword = password;
            ApiGet.ApiCredentials.UserID = username;
            ApiGet.RefreshCredentials();
        }

        internal async Task<int> GetUserThreads()
        {
            int numberThreads = 1;

            ApiGetDataOutcome userQuery = await ApiGet.GetList(stigzler.ScreenscraperWrapper.Data.Enums.ApiListRequest.UserInfo);

            if (userQuery.OverallOutcome == stigzler.ScreenscraperWrapper.Data.Enums.OverallOutcome.FullySuccessful)
            {
                numberThreads = ((User)userQuery.DataObject).MaxThreads;
            }

            return numberThreads;
        }

        internal async Task<List<ApiGetDataOutcome>> GetGameSearchOutcomes(List<ApiGameSearchParameters> apiGameSearchParameters)
        {
            List<ApiGetDataOutcome> getDataOutcomes = await Task.Run(()
                => ApiGet.GetGames(ApiSearchRequest.GameNameSearch, apiGameSearchParameters));

            return getDataOutcomes;
        }


    }
}
